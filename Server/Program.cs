using Game.Rules;
using Game.Server;

if (args.Length > 0 && args[0] == "arkadas")
{
    // sunucu arkadas KOD [isim]: a made-up friend who comes into the room. Instead of a code, lobi1 to lobi4: into an open lobby.
    Task Come(Friend who) => args[1].StartsWith("lobi") ? who.Wait((Scenario)int.Parse(args[1][4..])) : who.Join(args[1]);
    var friend = new Friend(MapFile.All(Path.Combine(AppContext.BaseDirectory, "Map")), args.Length > 2 ? args[2] : "Deniz", new Uri(Environment.GetEnvironmentVariable("SAVAS_SUNUCU") ?? "ws://127.0.0.1:5210/ws"));
    await friend.Connect();
    await Come(friend);
    // Comes back when the server has been started anew.
    while (true)
    {
        try
        {
            await friend.Listen();
        }
        catch (Exception) { }
        await Task.Delay(2000);
        try
        {
            await friend.Connect();
            await (friend.World != null ? friend.Reopen(false) : Come(friend));
        }
        catch (Exception) { }
    }
}

string folder = Environment.GetEnvironmentVariable("SAVAS_KLASOR") ?? Path.Combine(AppContext.BaseDirectory, "veri");
if (args.Length > 0 && args[0] == "rapor")
{
    // sunucu rapor [dosya]: what the matches played so far say.
    Console.Write(Findings.Tell(args.Length > 1 ? args[1] : Store.MatchesPath(folder), number => MapFile.NamesOf(Path.Combine(AppContext.BaseDirectory, "Map"), number)));
    return;
}

if (args.Length > 0 && args[0] == "son")
{
    // sunucu son [kaç maç]: the latest matches one by one, also those still being played.
    Console.Write(Findings.Latest(Store.MatchesPath(folder), args.Length > 1 && int.TryParse(args[1], out int count) ? count : 1, number => MapFile.NamesOf(Path.Combine(AppContext.BaseDirectory, "Map"), number)));
    return;
}

if (args.Length > 0 && args[0] == "sikayet")
{
    // sunucu sikayet: who has been complained about, and who is kept out.
    Console.Write(Court.Complaints(folder));
    return;
}

if (args.Length > 0 && args[0] is ("yasakla" or "affet"))
{
    // sunucu yasakla NUMARA [neden], sunucu affet NUMARA.
    if (args.Length < 2 || !int.TryParse(args[1], out int id)) Console.WriteLine("Kullanım: yasakla NUMARA [neden] | affet NUMARA");
    else Console.Write(args[0] == "yasakla" ? Court.Ban(folder, id, string.Join(' ', args.Skip(2))) : Court.Forgive(folder, id));
    return;
}

Manners.Learn(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Words", "kufur-tr.txt")));
var builder = WebApplication.CreateSlimBuilder(args);
builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; }).AddFilter("Microsoft", LogLevel.Warning);
// Only this computer can reach it unless told otherwise.
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("SAVAS_ADRES") ?? "http://127.0.0.1:5210");
var limits = new Limits();
builder.Services.AddSingleton(MapFile.All(Path.Combine(AppContext.BaseDirectory, "Map")));
builder.Services.AddSingleton(limits);
builder.Services.AddSingleton(new Store(folder));
builder.Services.AddSingleton<Passport>();
builder.Services.AddSingleton<Apple>();
builder.Services.AddSingleton<Hub>();
builder.Services.AddHostedService(s => s.GetRequiredService<Hub>());

var app = builder.Build();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
app.MapGet("/", (Hub hub) => hub.Health());
app.Map("/ws", async (HttpContext context, Hub hub, IHostApplicationLifetime life) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }
    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await hub.Serve(new Line(socket, Address.Of(context)), life.ApplicationStopping);
});
app.Run();
