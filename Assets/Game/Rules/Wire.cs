using System;

namespace Game.Rules
{
    /// <summary>
    /// What the game and the server say to each other: a word, a space and one of these as JSON. Only public fields, so that
    /// Unity and .NET write them alike. In "to" of a chat line a country, or one of the two below.
    /// </summary>
    public static class Wire
    {
        /// <summary>Raise it whenever rules, map or messages change: both sides must mean the same match.</summary>
        public const int Version = 4;
        public const int Everybody = -2, Allies = -1;
        /// <summary>Real seconds between two signs of life of the game, and after which the server gives it up.</summary>
        public const int BeatEvery = 8, Silence = 26;
        public const int NameLength = 14, TextLength = 160, CodeLength = 6;
        /// <summary>Letters and digits of a room code, without those that look alike.</summary>
        public const string CodeSigns = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        // From the game
        public const string Hello = "merhaba", List = "liste", Create = "kur", Join = "katil", Enter = "gir", Pick = "sec", Start = "baslat", Leave = "ayril", Open = "ac", Close = "kapat", Order = "emir", Say = "soyle", Beat = "atim", Lobbies = "lobiler", Wait = "lobi", Ready = "hazir", Block = "engelle", Report = "sikayet";
        /// <summary>Forget me: everything the server knows about this player. Answered by <see cref="Erased"/>.</summary>
        public const string Erase = "unut";
        /// <summary>A <see cref="MatchReport"/>. Said without telling who one is, and answered by <see cref="Kept"/>.</summary>
        public const string Summary = "ozet";
        // From the server
        public const string Welcome = "hosgeldin", Rooms = "odalar", Lobby = "oda", Opened = "acildi", Run = "yuru", Refused = "olmaz", Chat = "satir", Seats = "koltuklar", Error = "hata", LobbyList = "lobiler", Known = "hesapli", Kept = "ozetalindi", Erased = "unutuldu";

        /// <summary>Real seconds from the second player in a lobby to the start, and once everybody is ready.</summary>
        public const int Countdown = 120, ShortCountdown = 5;
    }

    public enum RoomState { Waiting, Running, Over }
    /// <summary>Picture orders in the chat.</summary>
    public enum Sign { None, Attack, Defend, Help, Peace }
    public enum Trouble { Version, NoRoom, Started, Taken, Full, TooMany, NotReady, NoSave, Crowded, BadName, Account, Waiting, Twice, Banned, Quiet }
    /// <summary>What somebody is reported for.</summary>
    public enum Reason { Name, Behaviour, Cheating }
    public enum NewsKind { Taken, Lost, Researched, Raid, StandIn, Fell, Wrecked, Blockade, Revolt, Rose, Incited, Stopped, Downed, Fled, Project, Razed, Freighter }

    [Serializable] public class HelloData
    {
        public string token, name;
        public int version;
        /// <summary>Proof of the account, for the open lobbies; empty for guests.</summary>
        public string pass;
        /// <summary>See <see cref="Medals.Badge"/>; only to show to the others.</summary>
        public int medals;
    }
    [Serializable] public class WelcomeData { public int id; public string name; public bool account; }
    [Serializable] public class ErrorData { public int trouble; public double seconds; }

    [Serializable] public class CreateData
    {
        public bool quick;
        public int level, scenario;
        /// <summary><see cref="MatchMaps.Newest"/>, or <see cref="MatchMaps.World"/> for a free match.</summary>
        public int map = MatchMaps.Newest;
    }
    /// <summary>With what the sign-in sheet of Apple gave, if there is an account behind the player.</summary>
    [Serializable] public class EraseData { public string apple; }
    /// <summary>Whether Apple has taken back its permission as well.</summary>
    [Serializable] public class ErasedData { public bool apple; }
    [Serializable] public class JoinData { public string code; }
    /// <summary>A room, and with it a country, or whether the match is still on the screen and only has to go on.</summary>
    [Serializable] public class RoomData { public int room, country = -1; public bool goesOn; }

    [Serializable] public class SeatData { public int id, country = -1, medals; public string name; public bool host, online, standIn, ready, blocked; }
    /// <summary>A waiting room. Open ones belong to nobody and start by themselves, in so many real seconds, or -1 while too few are there.</summary>
    [Serializable] public class LobbyData { public int room, you; public string code; public bool quick, open; public int level, scenario, map = MatchMaps.Newest; public double starts = -1; public SeatData[] seats; public LineData[] lines; }
    /// <summary>To sit down in the open room of a scenario, or to say one is ready.</summary>
    [Serializable] public class WaitData { public int scenario; public bool ready; }
    [Serializable] public class OpenLobbyData { public int scenario, seats, most; public double starts = -1; }
    /// <summary>The open rooms, and how many people are in them or playing.</summary>
    [Serializable] public class LobbiesData { public int players; public OpenLobbyData[] lobbies; }

    /// <summary>One of the player's matches in the list.</summary>
    [Serializable]
    public class CardData
    {
        public int room, state, country = -1, provinces, winner = -1, unread, scenario;
        /// <summary>Which of <see cref="MatchMaps"/> it is played on.</summary>
        public int map = MatchMaps.Newest;
        public string code;
        public bool quick;
        public string[] others;
        /// <summary>Game seconds since the start.</summary>
        public double time;
        /// <summary>Real seconds until the next enemy army arrives, or -1, and where.</summary>
        public double raid = -1;
        public int raidAt = -1, raidBy = -1, raidSize;
        /// <summary>Owner of every province.</summary>
        public int[] owners;
    }
    [Serializable] public class CardsData { public CardData[] cards; }

    [Serializable] public class SayData { public int room, to, sign, province = -1; public string text; }
    [Serializable] public class LineData { public int room, number, country, to, sign, province = -1; public string name, text; }

    /// <summary>An order as it was carried out; only the server writes these down.</summary>
    [Serializable] public class DueData { public long tick; public Command command; }
    /// <summary>What has changed for this player since the last view.</summary>
    [Serializable] public class RunData { public int room; public string view; }
    [Serializable] public class OrderData { public int room; public Command command; }
    [Serializable] public class RefusedData { public int room, kind, result; }
    /// <summary>Who is there. After somebody was blocked with the lines that are left to read.</summary>
    [Serializable] public class SeatsData { public int room; public SeatData[] seats; public bool fresh; public LineData[] lines; }
    [Serializable] public class BlockData { public int id; public bool on; }
    [Serializable] public class ReportData { public int id, reason; }

    /// <summary><c>more</c> is what is left of an army whose size was <c>what</c>, or where planes have fled to.</summary>
    [Serializable] public class NewsData { public int kind, province = -1, country = -1, what, more; public double seconds; }
    /// <summary>What happened while the player was gone.</summary>
    [Serializable] public class AwayData { public double seconds, money; public int before, now; public NewsData[] news; }

    [Serializable]
    public class OpenedData
    {
        public int room, country, scenario;
        /// <summary>How good the computers are; some maps give their countries another income then.</summary>
        public int level = (int)Difficulty.Normal;
        /// <summary>Which of <see cref="MatchMaps"/> it is played on.</summary>
        public int map = MatchMaps.Newest;
        /// <summary>In an open match strangers meet: only picture orders, no words.</summary>
        public bool quick, open;
        public SeatData[] seats;
        public LineData[] lines;
        /// <summary>All this player may know of the match, packed.</summary>
        public string view;
        /// <summary>The match is still on the screen and only has to go on.</summary>
        public bool goesOn;
        public int unread;
        public bool wasAway;
        public AwayData away;
    }
}
