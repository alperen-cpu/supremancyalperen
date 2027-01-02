using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Where a match was played.</summary>
    public enum ReportSource { Device, Friends, Open }

    /// <summary>How one country fared. Days begin with the end of the first one.</summary>
    [Serializable]
    public class CountryReport
    {
        public int country;
        public bool human;
        /// <summary>It won, alone or with its bloc. A computer took over from a human who left.</summary>
        public bool victor, left;
        /// <summary>Provinces and troops at the end of each game day, the last entry being the end of the match.</summary>
        public int[] cities, troops;
        /// <summary>Units and buildings made, by kind.</summary>
        public int[] made, built;
        public int[] research, generals;
        /// <summary>Battles won and lost, and units that fell in them.</summary>
        public int won, lost, fallen;
        /// <summary>Most units brought to storm one province.</summary>
        public int storm;
        /// <summary>Game hour in which it fell, or -1, and whether it rose again.</summary>
        public int fell = -1;
        public bool rose;
    }

    /// <summary>A city of a person, or one a person went for, was stormed.</summary>
    [Serializable]
    public struct StormNote
    {
        public int hour, province, by, on;
        /// <summary>Units of everybody on either side, all that joined counted.</summary>
        public int troops, foeTroops;
        /// <summary>Who won it, or -1 while it goes on.</summary>
        public int winner;
    }

    /// <summary>
    /// What is kept of a match to see how fair the game is: countries and numbers, nothing about the people who played.
    /// Only public fields, so that Unity and .NET write them alike.
    /// </summary>
    [Serializable]
    public class MatchReport
    {
        const int Form = 1, MostNotes = 300, MostDays = 40, MostCount = 1000000, MostHours = 24 * 1000;
        /// <summary>Matches given up earlier than this say nothing.</summary>
        const double Shortest = 6 * World.Hour;

        public int form = Form, balance = Balance.Edition;
        /// <summary>A number the match was dealt when it began. The same match sent again replaces what was there.</summary>
        public int id;
        public int map, scenario, level, source;
        public bool quick;
        /// <summary>Version of the game.</summary>
        public string app;
        /// <summary>Somebody won; otherwise the match was given up or the player is out.</summary>
        public bool over;
        /// <summary>Told while the match is still being played; a later one takes its place.</summary>
        public bool going;
        /// <summary>It was won with a rocket.</summary>
        public bool launched;
        public int winner = -1, hours;
        public CountryReport[] countries;
        /// <summary>The latest declarations of war and storms, none in reports of older versions of the game.</summary>
        public WarNote[] wars;
        public StormNote[] storms;

        /// <summary>Null when there is nothing worth telling.</summary>
        public static MatchReport Of(World w, MatchMap on, int map, Func<int, bool> human, Difficulty level, ReportSource source, bool quick, string app, bool going = false)
        {
            // After a win everybody just plays on.
            if (w.Endless || !w.Chronicle.Complete || w.Winner < 0 && w.Time < (going ? World.Hour : Shortest)) return null;
            var active = w.Active ?? on.playable;
            var countries = new List<CountryReport>();
            for (int c = 0; c < w.CountryCount; c++) if (active[c]) countries.Add(About(w, c, human(c)));
            return new MatchReport
            {
                id = w.Number, map = map, scenario = (int)w.Scenario, level = (int)level, source = (int)source, quick = quick, app = app,
                going = going && w.Winner < 0, wars = Latest(w.WarNotes), storms = Storms(w, human),
                over = w.Winner >= 0, winner = w.Winner, launched = w.Winner >= 0 && w.Launched(w.Winner), hours = (int)(w.Time / World.Hour), countries = countries.ToArray()
            };
        }

        static T[] Latest<T>(IReadOnlyList<T> notes)
        {
            var some = new T[Math.Min(MostNotes, notes.Count)];
            for (int i = 0; i < some.Length; i++) some[i] = notes[notes.Count - some.Length + i];
            return some;
        }

        static StormNote[] Storms(World w, Func<int, bool> human)
        {
            var all = new List<StormNote>();
            foreach (var clash in w.Chronicle.Clashes)
            {
                if (clash.OnRoad || !clash.parties.Exists(p => human(p.Owner))) continue;
                int on = OwnerAt(w, clash.Near, clash.Start);
                var holder = clash.parties.Find(p => p.Owner == on);
                int side = holder?.Side ?? 0;
                var by = clash.parties.Find(p => p.Side != side);
                if (by == null) continue;
                var note = new StormNote { hour = (int)(clash.Start / World.Hour), province = clash.Near, by = by.Owner, on = on, winner = clash.Winner };
                foreach (var p in clash.Parties) if (p.Side == side) note.foeTroops += p.Brought; else note.troops += p.Brought;
                all.Add(note);
            }
            return Latest(all);
        }

        static CountryReport About(World w, int country, bool human)
        {
            var r = new CountryReport { country = country, human = human, victor = w.HasWon(country), rose = w.WasReborn(country) };
            var story = w.Chronicle;
            int days = Math.Min(MostDays - 1, (int)(w.Time / World.Day));
            r.cities = new int[days + 1];
            for (int p = 0; p < w.ProvinceCount; p++) if (w.FirstOwnerOf(p) == country) r.cities[0]++;
            for (int d = 1; d <= days; d++) r.cities[d] = r.cities[0];
            foreach (var t in story.Takings)
            {
                int change = (t.To == country ? 1 : 0) - (t.From == country ? 1 : 0);
                for (int d = 0; d < days; d++) if (t.Time <= (d + 1) * World.Day) r.cities[d] += change;
            }
            r.cities[days] = w.CountProvinces(country);
            foreach (var (time, who) in story.Falls) if (who == country) r.fell = (int)(time / World.Hour);
            foreach (var clash in story.Clashes)
            {
                Party own = null, winner = null, holder = null;
                int held = clash.OnRoad ? -1 : OwnerAt(w, clash.Near, clash.Start);
                foreach (var p in clash.Parties)
                {
                    if (p.Owner == country) own = p;
                    if (p.Owner == clash.Winner) winner = p;
                    if (p.Owner == held) holder = p;
                }
                if (own == null) continue;
                if (clash.End >= 0) r.fallen += Math.Max(0, own.Brought - own.Left);
                if (winner != null && winner.Side == own.Side) r.won++; else if (winner != null) r.lost++;
                if (holder != null && holder.Side != own.Side) r.storm = Math.Max(r.storm, own.Brought);
            }
            var some = new List<int>();
            foreach (Tech t in Enum.GetValues(typeof(Tech))) if (w.Has(country, t)) some.Add((int)t);
            r.research = some.ToArray();
            r.generals = w.GeneralsOf(country).ConvertAll(g => (int)g.Kind).ToArray();
            r.troops = r.made = r.built = Array.Empty<int>();
            if (!w.Counted) return r;
            r.troops = new int[days + 1];
            for (int d = 0; d < days && d < w.DaysCounted; d++) r.troops[d] = w.TroopsAfter(d, country);
            r.troops[days] = w.TroopsOf(country);
            r.made = new int[Balance.UnitCount];
            for (int u = 0; u < r.made.Length; u++) r.made[u] = w.MadeBy(country, (Unit)u);
            r.built = new int[Balance.BuildingCount];
            for (int b = 0; b < r.built.Length; b++) r.built[b] = w.BuiltBy(country, (Building)b);
            return r;
        }

        static int OwnerAt(World w, int province, double time)
        {
            int owner = w.FirstOwnerOf(province);
            foreach (var t in w.Chronicle.Takings) if (t.Province == province && t.Time < time) owner = t.To;
            return owner;
        }

        /// <summary>Whether it could be a report at all. Anybody can send one, so nothing in it is believed unseen.</summary>
        public bool IsSound()
        {
            bool In(int value, int least, int most) => value >= least && value <= most;
            bool Row(int[] row, int longest, int most)
            {
                if (row == null || row.Length > longest) return false;
                foreach (int v in row) if (!In(v, 0, most)) return false;
                return true;
            }
            if (form != Form || !In(balance, 1, 10000) || !In(map, 1, MatchMaps.Count) || !Enum.IsDefined(typeof(Scenario), scenario) || !Enum.IsDefined(typeof(Difficulty), level) || !Enum.IsDefined(typeof(ReportSource), source)) return false;
            if (app == null || app.Length > 16 || !In(hours, 0, MostHours) || !In(winner, -1, 255) || over != winner >= 0) return false;
            foreach (char sign in app) if (sign != '.' && (sign < '0' || sign > '9')) return false;
            if (over && going || wars != null && wars.Length > MostNotes || storms != null && storms.Length > MostNotes) return false;
            foreach (var n in wars ?? Array.Empty<WarNote>())
                if (!In(n.hour, 0, MostHours) || !In(n.by, 0, 255) || !In(n.on, 0, 255) || !In(n.troops, 0, MostCount) || !In(n.foeTroops, 0, MostCount) || !In(n.cities, 0, 1000) || !In(n.foeCities, 0, 1000) || !In(n.foeIndustry, 0, 3000)) return false;
            foreach (var n in storms ?? Array.Empty<StormNote>())
                if (!In(n.hour, 0, MostHours) || !In(n.province, 0, 1000) || !In(n.by, 0, 255) || !In(n.on, 0, 255) || !In(n.troops, 0, MostCount) || !In(n.foeTroops, 0, MostCount) || !In(n.winner, -1, 255)) return false;
            if (countries == null || !In(countries.Length, 2, 64)) return false;
            var met = new HashSet<int>();
            foreach (var c in countries)
            {
                if (c == null || !In(c.country, 0, 255) || !met.Add(c.country)) return false;
                if (!Row(c.cities, MostDays, 1000) || !Row(c.troops, MostDays, MostCount) || !Row(c.made, 16, MostCount) || !Row(c.built, 16, MostCount) || !Row(c.research, 64, 63) || !Row(c.generals, 8, 63)) return false;
                if (!In(c.won, 0, MostCount) || !In(c.lost, 0, MostCount) || !In(c.fallen, 0, MostCount) || !In(c.storm, 0, MostCount) || !In(c.fell, -1, MostHours)) return false;
            }
            if (!Array.TrueForAll(countries, c => over || !c.victor)) return false;
            return !over || met.Contains(winner);
        }
    }
}
