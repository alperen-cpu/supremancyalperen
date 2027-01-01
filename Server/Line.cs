using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Game.Rules;

namespace Game.Server;

/// <summary>One connected game. Sending never blocks; a game that does not read is cut off.</summary>
sealed class Line(WebSocket socket, string address)
{
    const int Longest = 8 * 1024, MostWaiting = 512;
    const double Burst = 40, PerSecond = 15;

    readonly Channel<string> outgoing = Channel.CreateBounded<string>(new BoundedChannelOptions(MostWaiting) { SingleReader = true });
    readonly CancellationTokenSource closing = new();
    double allowance = Burst;
    long asked = Environment.TickCount64;

    /// <summary>Where it comes from.</summary>
    public string Address => address;
    /// <summary>Real seconds since it was opened.</summary>
    public double Age => (Environment.TickCount64 - born) / 1000.0;
    readonly long born = Environment.TickCount64;
    /// <summary>Its account is being looked at, and the open lobby it wants to go to after that, or -1.</summary>
    public bool Checking;
    /// <summary>Its player is being forgotten.</summary>
    public bool Erasing;
    public int Wanted = -1, Checks;

    /// <summary>Set once it has said who it is.</summary>
    public Person Person;
    /// <summary>The match on its screen, and the waiting room on its screen.</summary>
    public Room Match, Lobby;
    /// <summary>What it has been shown of the match.</summary>
    public Lens Lens;
    /// <summary>Wrong room codes so far; guessing is not a way in.</summary>
    public int Misses;

    public void Send(string word, object data)
    {
        if (!outgoing.Writer.TryWrite(word + " " + Json.Text(data))) closing.Cancel();
    }

    /// <summary>Real seconds since it last said something.</summary>
    public double Silence => (Environment.TickCount64 - Interlocked.Read(ref asked)) / 1000.0;

    public void Cut() => closing.Cancel();

    /// <summary>Runs until either side hangs up.</summary>
    public async Task Run(Action<string> heard, CancellationToken stopping)
    {
        using var both = CancellationTokenSource.CreateLinkedTokenSource(closing.Token, stopping);
        var writing = Write(both.Token);
        try
        {
            var buffer = new byte[Longest];
            while (true)
            {
                int length = 0;
                WebSocketReceiveResult part;
                do
                {
                    if (length == buffer.Length) return;
                    part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), both.Token);
                    length += part.Count;
                } while (!part.EndOfMessage);
                if (part.MessageType != WebSocketMessageType.Text) return;
                if (!Allowed()) return;
                heard(Encoding.UTF8.GetString(buffer, 0, length));
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException) { }
        finally
        {
            closing.Cancel();
            await writing;
        }
    }

    bool Allowed()
    {
        long now = Environment.TickCount64;
        allowance = Math.Min(Burst, allowance + (now - asked) / 1000.0 * PerSecond) - 1;
        Interlocked.Exchange(ref asked, now);
        return allowance >= 0;
    }

    async Task Write(CancellationToken stop)
    {
        try
        {
            await foreach (string text in outgoing.Reader.ReadAllAsync(stop))
                await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, stop);
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException)
        {
            closing.Cancel();
        }
    }
}
