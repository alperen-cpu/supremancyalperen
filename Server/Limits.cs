using Game.Rules;

namespace Game.Server;

/// <summary>Waiting times in real seconds. Tests make them short through the environment.</summary>
sealed class Limits
{
    static double Env(string name, double usual) => double.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : usual;

    readonly double away = Env("SAVAS_BOT_SANIYE", 24 * 3600), quickAway = Env("SAVAS_BOT_SANIYE_HIZLI", 600), openAway = 90, telling = Env("SAVAS_YOKKEN_SANIYE", 600);

    /// <summary>How long somebody may stay away before a computer looks after the country.</summary>
    public double StandInAfter(RoomFile room) => room.open ? Math.Min(openAway, quickAway) : room.quick ? quickAway : away;
    /// <summary>An absence shorter than this needs no report.</summary>
    public double WorthTelling(bool quick) => quick ? Math.Min(telling, 120) : telling;
    /// <summary>How many times faster than usual matches run, to try one out from beginning to end.</summary>
    public readonly double Speed = Env("SAVAS_HIZ", 1);
    public readonly double SaveEvery = 30;
    public readonly int RoomsPerPerson = 6;
    /// <summary>For the whole server, so that strangers cannot fill it up.</summary>
    public readonly int Lines = (int)Env("SAVAS_EN_COK_BAGLANTI", 200), Rooms = 60, Persons = 5000;
    /// <summary>For one address, so that a single computer cannot fill it up either: connections at a time, and newcomers a day.</summary>
    public readonly int LinesPerAddress = (int)Env("SAVAS_ADRES_BAGLANTI", 10), NewPerAddress = (int)Env("SAVAS_ADRES_YENI", 20);
    /// <summary>Summaries of matches taken from one address a day.</summary>
    public readonly int SummariesPerAddress = 40;
    /// <summary>The same for matches still being played, and how many of these are kept.</summary>
    public readonly int GoingPerAddress = 1000, MostGoing = 2000;
    /// <summary>Seconds a connection may take to say who it is.</summary>
    public readonly double Greeting = Env("SAVAS_SELAM", 10);
    /// <summary>Who has never played is forgotten after this many days.</summary>
    public readonly double ForgetAfter = Env("SAVAS_UNUT_GUN", 3);
    /// <summary>Who has played but never came back after this many days, and complaints as old as that. The privacy text says so.</summary>
    public readonly double ForgetPlayed = 365, ForgetReports = 90;
    /// <summary>Open lobbies are only for people with an account.</summary>
    public readonly bool NeedAccount = Env("SAVAS_HESAP", 1) != 0;
    /// <summary>Chat: so many lines at once, then one every so many seconds. Who goes on is silent for a while, longer every time.</summary>
    public readonly double Talk = Env("SAVAS_SOZ", 5), TalkEvery = Env("SAVAS_SOZ_SANIYE", 2), Silence = Env("SAVAS_SUS", 10), LongestSilence = 300;

    /// <summary>Real seconds somebody waits who has left two open matches within a day; more after the third and the fourth.</summary>
    public readonly double FledWait = Env("SAVAS_KACAK", 300);
    /// <summary>Seconds from the second player to the start of an open match, and how long a place there is kept without a sign of life.</summary>
    public readonly double Countdown = Env("SAVAS_SAYIM", Wire.Countdown), KeepSeat = Env("SAVAS_KOLTUK", 30);
    /// <summary>Finished open matches are only kept to be looked at once more.</summary>
    public readonly TimeSpan KeepOpenOver = TimeSpan.FromHours(2);
    public readonly TimeSpan KeepOver = TimeSpan.FromDays(7), KeepWaiting = TimeSpan.FromDays(7);
}
