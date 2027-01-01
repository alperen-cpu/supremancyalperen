using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The connection to the server for matches with friends. Outlives scenes: opening a match loads the scene anew.
    /// Everything is heard and told on the main thread, from <see cref="Tick"/>.
    /// </summary>
    public static class Online
    {
        public enum State { Off, Connecting, On }

        const string TokenKey = "cevrimici.anahtar", NameKey = "cevrimici.ad", ServerKey = "cevrimici.sunucu";
        const string Home = "wss://savas.alperensah.com/ws";
        /// <summary>Where the server runs. In the Editor that is this computer while its own server is open.</summary>
        public static string Server
        {
            get
            {
#if UNITY_EDITOR
                if (Local) return "ws://127.0.0.1:5210/ws";
#endif
                return PlayerPrefs.GetString(ServerKey, Home);
            }
        }
#if UNITY_EDITOR
        public static bool Local => UnityEditor.SessionState.GetInt("arkadas.sunucu", 0) != 0;
#endif
        const float LongestWait = 15;

        static readonly ConcurrentQueue<(int line, string text)> heard = new ConcurrentQueue<(int, string)>();
        static Wired wired;
        static int count;
        static float retryAt, wait, beatAt;
        static bool wanted;

        /// <summary>One connection; a new one is made after every loss.</summary>
        sealed class Wired
        {
            public readonly int number = ++count;
            public readonly ClientWebSocket socket = new ClientWebSocket();
            public readonly CancellationTokenSource stop = new CancellationTokenSource();
            public readonly SemaphoreSlim sending = new SemaphoreSlim(1);
            public volatile bool open, lost;
        }

        public static State Now { get; private set; }
        public static string Name
        {
            get => PlayerPrefs.GetString(NameKey, "");
            set => PlayerPrefs.SetString(NameKey, value);
        }
        public static int Id { get; private set; }
        /// <summary>Real seconds the last <see cref="Trouble.Waiting"/> still lasts.</summary>
        public static double Held { get; private set; }
        /// <summary>The server knows this player's account, and whether it has been shown one on this connection.</summary>
        static bool known, shown;

        /// <summary>The waiting room on the screen, or null.</summary>
        public static LobbyData Lobby { get; private set; }
        /// <summary>The match on the screen, or null.</summary>
        public static OpenedData Match { get; private set; }
        public static CardData[] Cards { get; private set; } = Array.Empty<CardData>();
        public static readonly List<LineData> Lines = new List<LineData>();
        public static SeatData[] Seats { get; private set; } = Array.Empty<SeatData>();
        /// <summary>The lobbies anybody may join, as last heard, or null.</summary>
        public static LobbiesData Lobbies { get; private set; }
        /// <summary>When the last word about a countdown came.</summary>
        static float countedAt;
        /// <summary>Real seconds left of a countdown the server has just told, or -1.</summary>
        public static double StartsIn(double told) => told < 0 ? -1 : Math.Max(0, told - (Time.realtimeSinceStartup - countedAt));
        /// <summary>Chat lines not looked at yet.</summary>
        public static int Unread { get; set; }
        /// <summary>To be shown once the match is on the screen.</summary>
        public static AwayData Away { get; set; }

        public static event Action Changed;
        public static event Action<Trouble> Failed;
        public static event Action<LineData> Said;
        /// <summary>A match has come and wants the scene to load.</summary>
        public static event Action MatchReady;
        public static event Action<RunData> Ran;
        /// <summary>The connection is back; this is how the match stands now.</summary>
        public static event Action<byte[]> Resumed;
        public static event Action<RefusedData> Refused;
        /// <summary>The match is on the screen, so after a gap it can go on there.</summary>
        public static bool Showing;

        /// <summary>Whether there is a server to play on.</summary>
        public static bool Available => true;
        /// <summary>This player has been to the server before.</summary>
        public static bool Known => PlayerPrefs.HasKey(TokenKey);
        /// <summary>Matches that want to be looked at.</summary>
        public static int Alerts => Array.FindAll(Cards, c => c.raid >= 0 || c.unread > 0).Length;

        /// <summary>Somebody waits for an answer: a room to be made, joined or opened.</summary>
        public static bool Asking { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Hang();
            wanted = false;
            Now = State.Off;
            Lobby = null;
            Lobbies = null;
            Match = null;
            Away = null;
            Cards = Array.Empty<CardData>();
            Seats = Array.Empty<SeatData>();
            Lines.Clear();
            Unread = 0;
            Asking = false;
            Changed = null;
            Failed = null;
            Said = null;
            MatchReady = null;
            Ran = null;
            Refused = null;
            Resumed = null;
            Showing = false;
            Application.quitting -= Hang;
            Application.quitting += Hang;
        }

        /// <summary>Made up once on this device; whoever holds it is this player.</summary>
        static string Token
        {
            get
            {
                string token = PlayerPrefs.GetString(TokenKey, "");
                if (token.Length >= 32) return token;
                var bytes = new byte[24];
                using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
                token = BitConverter.ToString(bytes).Replace("-", "");
                PlayerPrefs.SetString(TokenKey, token);
                PlayerPrefs.Save();
                return token;
            }
        }

        static HelloData Me() => new HelloData { token = Token, name = Name, version = Wire.Version, pass = Account.Pass, medals = MedalBox.Mine.Badge };

        // ---- Connection ----

        public static void Connect()
        {
            wanted = true;
            if (Now == State.Off) Dial();
        }

        /// <summary>Leaves rooms and matches and hangs up.</summary>
        public static void Disconnect()
        {
            wanted = false;
            Lobby = null;
            Match = null;
            Hang();
            Now = State.Off;
            Changed?.Invoke();
        }

        static void Hang()
        {
            wired?.stop.Cancel();
            wired?.socket.Abort();
            wired = null;
            Asking = false;
            while (heard.TryDequeue(out _)) { }
        }

        static void Dial()
        {
            Now = State.Connecting;
            wired = new Wired();
            // Read here: other threads may not ask Unity.
            string server = Server, hello = JsonUtility.ToJson(Me());
            (known, shown) = (false, Account.Pass != null);
            var mine = wired;
            Task.Run(() => Listen(mine, server, hello));
            Changed?.Invoke();
        }

        static async Task Listen(Wired w, string server, string hello)
        {
            try
            {
                using (var patience = CancellationTokenSource.CreateLinkedTokenSource(w.stop.Token))
                {
                    patience.CancelAfter(8000);
                    await w.socket.ConnectAsync(new Uri(server), patience.Token).ConfigureAwait(false);
                }
                w.open = true;
                await Write(w, Wire.Hello + " " + hello).ConfigureAwait(false);
                var buffer = new byte[32 * 1024];
                var text = new MemoryStream();
                while (true)
                {
                    text.SetLength(0);
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await w.socket.ReceiveAsync(new ArraySegment<byte>(buffer), w.stop.Token).ConfigureAwait(false);
                        if (part.MessageType == WebSocketMessageType.Close) return;
                        text.Write(buffer, 0, part.Count);
                    } while (!part.EndOfMessage);
                    heard.Enqueue((w.number, Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length)));
                }
            }
            catch (Exception)
            {
                // Whatever went wrong, the answer is the same: try again.
            }
            finally
            {
                w.lost = true;
            }
        }

        static async Task Write(Wired w, string text)
        {
            await w.sending.WaitAsync().ConfigureAwait(false);
            try
            {
                await w.socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, w.stop.Token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                w.lost = true;
            }
            finally
            {
                w.sending.Release();
            }
        }

        static bool Send(string word, object data = null)
        {
            var w = wired;
            if (Now != State.On || w == null || w.lost) return false;
            string text = word + " " + (data == null ? "{}" : JsonUtility.ToJson(data));
            Task.Run(() => Write(w, text));
            return true;
        }

        /// <summary>Call once a picture.</summary>
        public static void Tick()
        {
            while (heard.TryDequeue(out var item)) if (wired != null && item.line == wired.number) Hear(item.text);
            if (wired != null && wired.lost)
            {
                Hang();
                Now = State.Connecting;
                wait = Mathf.Clamp(wait * 2, 1, LongestWait);
                retryAt = Time.realtimeSinceStartup + wait;
                Changed?.Invoke();
            }
            if (Now == State.On && Time.realtimeSinceStartup >= beatAt)
            {
                beatAt = Time.realtimeSinceStartup + Wire.BeatEvery;
                Send(Wire.Beat);
            }
            // Signed in after the connection was made.
            if (Now == State.On && !known && !shown && Account.Pass != null) shown = Send(Wire.Hello, Me());
            if (wanted && wired == null && Time.realtimeSinceStartup >= retryAt) Dial();
        }

        /// <summary>Tries at once instead of waiting; the game has just come to the front.</summary>
        public static void Hurry() => retryAt = wait = 0;

        static void Hear(string text)
        {
            int space = text.IndexOf(' ');
            string json = text.Substring(space + 1);
            T Read<T>() => JsonUtility.FromJson<T>(json);
            switch (text.Substring(0, space))
            {
                case Wire.Welcome:
                    var me = Read<WelcomeData>();
                    Id = me.id;
                    Name = me.name;
                    known = me.account;
                    bool again = Now == State.On;
                    Now = State.On;
                    wait = 0;
                    if (again)
                    {
                        // Only a new name or the account.
                        Changed?.Invoke();
                        break;
                    }
                    if (Match != null) Send(Wire.Open, new RoomData { room = Match.room, goesOn = Showing });
                    else if (Lobby != null) Send(Wire.Enter, new RoomData { room = Lobby.room });
                    else Refresh();
                    Changed?.Invoke();
                    break;
                case Wire.Known:
                    known = true;
                    break;
                case Wire.Rooms:
                    Cards = Read<CardsData>().cards ?? Array.Empty<CardData>();
                    Changed?.Invoke();
                    break;
                case Wire.Lobby:
                    Lobby = Read<LobbyData>();
                    countedAt = Time.realtimeSinceStartup;
                    Asking = false;
                    Seats = Lobby.seats;
                    Take(Lobby.lines);
                    Changed?.Invoke();
                    break;
                case Wire.LobbyList:
                    Lobbies = Read<LobbiesData>();
                    countedAt = Time.realtimeSinceStartup;
                    Changed?.Invoke();
                    break;
                case Wire.Opened:
                    Open(Read<OpenedData>());
                    break;
                case Wire.Run:
                    var run = Read<RunData>();
                    if (Match != null && run.room == Match.room) Ran?.Invoke(run);
                    break;
                case Wire.Refused:
                    Refused?.Invoke(Read<RefusedData>());
                    break;
                case Wire.Seats:
                    var seats = Read<SeatsData>();
                    if (Match == null || seats.room != Match.room) break;
                    Seats = seats.seats;
                    if (seats.fresh) Take(seats.lines);
                    Changed?.Invoke();
                    break;
                case Wire.Chat:
                    var line = Read<LineData>();
                    Lines.Add(line);
                    Said?.Invoke(line);
                    break;
                case Wire.Error:
                    Asking = false;
                    var error = Read<ErrorData>();
                    var trouble = (Trouble)error.trouble;
                    Held = error.seconds;
                    if (trouble == Trouble.NoRoom)
                    {
                        Lobby = null;
                        Refresh();
                    }
                    Failed?.Invoke(trouble);
                    // A game too old for the server will not get younger by asking again.
                    if (trouble == Trouble.Version || trouble == Trouble.Banned) Disconnect();
                    Changed?.Invoke();
                    break;
            }
        }

        static void Take(LineData[] lines)
        {
            Lines.Clear();
            if (lines != null) Lines.AddRange(lines);
        }

        static void Open(OpenedData data)
        {
            bool goesOn = data.goesOn && Showing;
            Asking = false;
            Lobby = null;
            Seats = data.seats;
            Take(data.lines);
            Unread = goesOn ? Unread + data.unread : data.unread;
            // The match keeps its place but not its bulk.
            Match = data;
            if (goesOn)
            {
                Resumed?.Invoke(TakeView());
                Changed?.Invoke();
                return;
            }
            Away = data.wasAway ? data.away : null;
            MatchReady?.Invoke();
        }

        /// <summary>The first view of the match that has just been opened; it can be taken once.</summary>
        public static byte[] TakeView()
        {
            if (Match == null || string.IsNullOrEmpty(Match.view)) return null;
            var view = OnlineMatch.Unpack(Match.view);
            Match.view = null;
            return view;
        }

        // ---- Being forgotten ----

        /// <summary>
        /// Has the server forget this player, over a connection of its own. Throws when it could not be reached.
        /// Returns whether Apple has taken its permission back as well.
        /// </summary>
        /// <param name="code">See <see cref="AppleSignIn.Proof"/>.</param>
        public static async Task<bool> Erase(string code)
        {
            Disconnect();
            string server = Server, hello = Wire.Hello + " " + JsonUtility.ToJson(Me()), ask = Wire.Erase + " " + JsonUtility.ToJson(new EraseData { apple = code });
            bool account = Account.Pass != null;
            string answer = await Task.Run(() => Erase(server, hello, ask, account));
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(NameKey);
            PlayerPrefs.Save();
            Cards = Array.Empty<CardData>();
            Lines.Clear();
            Changed?.Invoke();
            return answer != null && JsonUtility.FromJson<ErasedData>(answer).apple;
        }

        /// <summary>The server's answer, or null for somebody it does not let in any more.</summary>
        static async Task<string> Erase(string server, string hello, string ask, bool account)
        {
            using var patience = new CancellationTokenSource(25000);
            using var socket = new ClientWebSocket();
            Task Say(string text) => socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, patience.Token);
            await socket.ConnectAsync(new Uri(server), patience.Token).ConfigureAwait(false);
            await Say(hello).ConfigureAwait(false);
            var buffer = new byte[32 * 1024];
            var heard = new MemoryStream();
            bool asked = false;
            while (true)
            {
                heard.SetLength(0);
                WebSocketReceiveResult part;
                do
                {
                    part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), patience.Token).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close) throw new IOException("Sunucu kapattı");
                    heard.Write(buffer, 0, part.Count);
                } while (!part.EndOfMessage);
                string text = Encoding.UTF8.GetString(heard.GetBuffer(), 0, (int)heard.Length);
                int space = text.IndexOf(' ');
                string word = text.Substring(0, space), json = text.Substring(space + 1);
                if (word == Wire.Erased) return json;
                if (word == Wire.Error)
                {
                    var trouble = (Trouble)JsonUtility.FromJson<ErrorData>(json).trouble;
                    if (trouble == Trouble.Banned) return null;
                    if (trouble == Trouble.Version || trouble == Trouble.Crowded) throw new IOException("Sunucu: " + trouble);
                }
                if (asked || word != Wire.Welcome && word != Wire.Known) continue;
                // Once it knows the account it also forgets what that has done on other devices.
                if (word == Wire.Welcome && account && !JsonUtility.FromJson<WelcomeData>(json).account) continue;
                asked = true;
                await Say(ask).ConfigureAwait(false);
            }
        }

        // ---- What the player does ----

        public static void Refresh() => Send(Wire.List);
        public static void Rename(string name)
        {
            Name = name.Trim();
            Send(Wire.Hello, Me());
        }
        /// <param name="map">Which of <see cref="MatchMaps"/>.</param>
        public static void Create(bool quick, Difficulty level, Scenario scenario = Scenario.Free, int map = MatchMaps.Newest) =>
            Asking = Send(Wire.Create, new CreateData { quick = quick, level = (int)level, scenario = (int)scenario, map = map });
        /// <summary>No more lines or name of somebody in the same room, or again.</summary>
        public static void Block(int person, bool on) => Send(Wire.Block, new BlockData { id = person, on = on });
        public static bool Report(int person, Reason reason) => Send(Wire.Report, new ReportData { id = person, reason = (int)reason });
        public static void AskLobbies() => Send(Wire.Lobbies);
        /// <summary>Sits down in the open lobby of a scenario.</summary>
        public static void Wait(Scenario scenario) => Asking = Send(Wire.Wait, new WaitData { scenario = (int)scenario });
        public static void Ready(bool ready) => Send(Wire.Ready, new WaitData { ready = ready });
        public static void Join(string code) => Asking = Send(Wire.Join, new JoinData { code = code });
        public static void Enter(int room) => Asking = Send(Wire.Enter, new RoomData { room = room });
        public static void Pick(int country) => Send(Wire.Pick, new RoomData { country = country });
        public static void Start() => Asking = Send(Wire.Start);

        /// <summary>Gives up the seat in the waiting room.</summary>
        public static void Quit()
        {
            Send(Wire.Leave);
            Lobby = null;
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Goes back to the list; the seat is kept.</summary>
        public static void Close()
        {
            Send(Wire.Close);
            Lobby = null;
            Match = null;
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Something was not understood: asks for everything once more.</summary>
        public static void Again()
        {
            if (Match != null) Send(Wire.Open, new RoomData { room = Match.room, goesOn = Showing });
        }

        public static bool Order(Command command) => Match != null && Send(Wire.Order, new OrderData { room = Match.room, command = command });

        public static bool Say(int to, string text, Sign sign = Sign.None, int province = -1)
        {
            int room = Match?.room ?? Lobby?.room ?? -1;
            return room >= 0 && Send(Wire.Say, new SayData { room = room, to = to, text = text, sign = (int)sign, province = province });
        }
    }
}
