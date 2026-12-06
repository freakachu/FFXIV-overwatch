using System.Net;
using System.Security.Cryptography;
using System.Text;
using ChildSafety;

namespace ChildSafety.Server;

public static class ServerHost
{
    public const string CookieName = "child_safety";

    public static WebApplication Build(ServerOptions options)
    {
        // The ASP.NET container image sets a port on every interface. Drop that
        // before the host is built so only the private addresses below are used.
        Environment.SetEnvironmentVariable("ASPNETCORE_URLS", null);
        Environment.SetEnvironmentVariable("ASPNETCORE_HTTP_PORTS", null);
        Environment.SetEnvironmentVariable("ASPNETCORE_HTTPS_PORTS", null);
        var builder = WebApplication.CreateBuilder();
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.WebHost.UseUrls(options.Urls.ToArray());
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 1_048_576);
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.PropertyNamingPolicy = RecordJson.Options.PropertyNamingPolicy;
            json.SerializerOptions.PropertyNameCaseInsensitive = true;
            json.SerializerOptions.DefaultIgnoreCondition = RecordJson.Options.DefaultIgnoreCondition;
        });
        builder.Services.AddSingleton(new Store(Path.Combine(options.DataDirectory, "records.db")));

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            if (context.Request.Path.StartsWithSegments("/api") && !BearerMatches(context, options.Token))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "A token is required." }, RecordJson.Options);
                return;
            }

            await next();
        });

        app.MapGet("/", (HttpContext context, Store store) =>
        {
            if (!CookieMatches(context, options.Token))
                return Results.Content(Dashboard.Login(false), "text/html; charset=utf-8");

            var selected = context.Request.Query["character"].ToString();
            return Results.Content(Dashboard.Render(store.Load(selected)), "text/html; charset=utf-8");
        });

        app.MapPost("/login", async (HttpContext context) =>
        {
            var form = await context.Request.ReadFormAsync();
            if (!TokenEquals(form["token"].ToString(), options.Token))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(Dashboard.Login(true));
                return;
            }

            context.Response.Cookies.Append(CookieName, options.Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                IsEssential = true,
                Path = "/",
                MaxAge = TimeSpan.FromDays(30),
            });
            context.Response.Redirect("/");
        });

        app.MapGet("/logout", (HttpContext context) =>
        {
            context.Response.Cookies.Delete(CookieName);
            return Results.Redirect("/");
        });

        app.MapPost(Api.Chat, (ChatBatch? batch, Store store) => Save(batch?.Records,  store.SaveChat));
        app.MapPost(Api.Gil, (GilBatch? batch, Store store) => Save(batch?.Records, store.SaveGil));
        return app;
    }

    private static IResult Save<T>(List<T>? records, Func<List<T>, (List<Guid> Accepted, List<Guid> Rejected)> save)
    {
        if (records is null)
            return Results.BadRequest(new { error = "Expected a records array." });
        if (records.Count > 200)
            return Results.BadRequest(new { error = "Too many records." });

        var (accepted, rejected) = save(records);
        return Results.Json(new AcceptResponse { Accepted = accepted, Rejected = rejected }, RecordJson.Options);
    }

    private static bool BearerMatches(HttpContext context, string token)
    {
        var header = context.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        return TokenEquals(header[prefix.Length..].Trim(), token);
    }

    private static bool CookieMatches(HttpContext context, string token) =>
        context.Request.Cookies.TryGetValue(CookieName, out var value) && TokenEquals(value, token);

    public static bool TokenEquals(string? provided, string expected)
    {
        var left = SHA256.HashData(Encoding.UTF8.GetBytes(provided ?? ""));
        var right = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
