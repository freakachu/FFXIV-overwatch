using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dalamud.Plugin.Services;

namespace ChildSafety;

public sealed class HomeUploader : IDisposable
{
    private readonly PluginConfig config;
    private readonly Spool spool;
    private readonly IPluginLog log;
    private readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    private readonly CancellationTokenSource cts = new();
    private Task? loop;

    public HomeUploader(PluginConfig config, Spool spool, IPluginLog log)
    {
        this.config = config;
        this.spool = spool;
        this.log = log;
    }

    public void Start() => this.loop = Task.Run(() => this.RunAsync(this.cts.Token));

    public void Dispose()
    {
        this.cts.Cancel();
        try
        {
            this.loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
        }

        this.http.Dispose();
        this.cts.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await this.PumpAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                this.log.Warning(ex, "Home server upload failed");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task PumpAsync(CancellationToken cancellationToken)
    {
        var (url, token) = this.config.Snapshot();
        if (string.IsNullOrWhiteSpace(token) || !LanAddress.TryUploadOrigin(url, out var origin) || origin is null)
            return;

        await this.PostAsync(origin, token, this.spool.ReadChat(), Api.Chat, this.spool.RetainChat, cancellationToken);
        await this.PostAsync(origin, token, this.spool.ReadGil(), Api.Gil, this.spool.RetainGil, cancellationToken);
    }

    private async Task PostAsync<T>(
        Uri origin,
        string token,
        List<T> records,
        string path,
        Action<IReadOnlyCollection<Guid>> retain,
        CancellationToken cancellationToken)
    {
        if (records.Count == 0)
            return;

        var remove = new List<Guid>();
        for (var offset = 0; offset < records.Count; offset += 100)
        {
            var chunk = records.Skip(offset).Take(100).ToList();
            var response = await this.SendAsync(origin, token, path, chunk, cancellationToken);
            if (response is null)
                break;

            remove.AddRange(response.Accepted);
            remove.AddRange(response.Rejected);
        }

        if (remove.Count > 0)
            retain(remove);
    }

    private async Task<AcceptResponse?> SendAsync<T>(
        Uri origin,
        string token,
        string path,
        List<T> records,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new RecordEnvelope<T>(records), options: RecordJson.Options);
        using var response = await this.http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            this.log.Warning("Home server returned {Status} for {Path}", (int)response.StatusCode, path);
            return null;
        }

        return await response.Content.ReadFromJsonAsync<AcceptResponse>(RecordJson.Options, cancellationToken);
    }

    private sealed class RecordEnvelope<T>(List<T> records)
    {
        public List<T> Records { get; } = records;
    }
}
