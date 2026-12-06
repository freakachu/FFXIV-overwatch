using ChildSafety.Server;

if (!ServerOptions.TryLoad(args, out var options, out var error, out var help))
{
    if (help)
    {
        Console.WriteLine(ServerOptions.Help);
        return 0;
    }

    Console.Error.WriteLine(error);
    return 1;
}

if (options is null)
    return 1;

Console.WriteLine("Child safety server");
Console.WriteLine("Listening:");
foreach (var url in options.Urls)
    Console.WriteLine("  " + url);

Console.WriteLine("Records and token: " + options.DataDirectory);
if (options.TokenWasGenerated || options.PrintToken)
{
    Console.WriteLine("Token: " + options.Token);
    Console.WriteLine("Put this token in the plugin settings on each child's client.");
}
else
{
    Console.WriteLine("The token is in server.json in that folder.");
}

Console.WriteLine("Open one of the addresses above from a browser on this home network.");
Console.WriteLine("Do not forward this port to the internet.");

var app = ServerHost.Build(options);
app.Run();
return 0;
