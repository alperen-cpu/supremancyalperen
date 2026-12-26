using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum Ending { Conquered, Defended, Won, Lost, Repelled }

    /// <summary>A battle the film shows from close up, seen from the player's side.</summary>
    public sealed class Scene
    {
        /// <summary>Seconds of the war at which the film stops for it.</summary>
        public double At { get; internal set; }
        public int Province { get; internal set; }
        public int Foe { get; internal set; }
        /// <summary>Infantry, tanks and guns.</summary>
        public int[] Mine { get; internal set; }
        public int[] Theirs { get; internal set; }
        public int MineLeft { get; internal set; }
        public int TheirsLeft { get; internal set; }
        public Ending Ending { get; internal set; }
        public bool Good => Ending < Ending.Lost;
        /// <summary>The province changed hands with this battle.</summary>
        public bool Taken => Ending == Ending.Conquered || Ending == Ending.Lost;
        internal Clash clash;
        /// <summary>Large battles between equals make the best pictures.</summary>
        internal int Worth => clash.Size / 4 + 4 * Math.Min(Mine[0] + Mine[1] + Mine[2], Theirs[0] + Theirs[1] + Theirs[2]);
    }

    /// <summary>
    /// The script of the film of a match: when what is shown. The quiet first days pass faster than the busy ones, and the
    /// war stands still while a battle is shown from close up.
    /// </summary>
    public sealed class Film
    {
        public const double Intro = 2.2, Outro = 4.2, SceneLength = 5.4, SpreadLength = .7, TakenAt = 4.1;
        const double Shortest = 12, Longest = 27;
        const int Steps = 600, MostScenes = 4, SmallestDefeat = 8;

        public struct Take
        {
            public double At;
            public int Province, From, To;
            /// <summary>The close scene that shows it, so that it does not spread on the map once more; -1 for none.</summary>
            public int Scene;
            public bool Staged => Scene >= 0;
        }

        public struct Fire
        {
            public double Start, End;
            public int Near, Size;
        }

        public struct March
        {
            public double Start, End;
            public Track Track;
        }

        public struct Star
        {
            public double At;
            public Honour Honour;
        }

        readonly double[] share = new double[Steps + 1];
        readonly int[] first;
        readonly double end;

        public int Player { get; }
        /// <summary>Whose victory ends the film; -1 when the match goes on without the player.</summary>
        public int Winner { get; }
        /// <summary>Seconds the war takes, without the scenes.</summary>
        public double WarLength { get; }
        /// <summary>Seconds from the first picture until the end card is complete.</summary>
        public double Length => Intro + WarLength + Scenes.Count * SceneLength + Outro;
        public int Days => Math.Max(1, (int)Math.Ceiling(end / World.Day));
        /// <summary>Battles the player took part in.</summary>
        public int Battles { get; }
        public readonly List<Take> Takes = new List<Take>();
        public readonly List<Scene> Scenes = new List<Scene>();
        public readonly List<Fire> Fires = new List<Fire>();
        /// <summary>The player's armies first, then the large ones.</summary>
        public readonly List<March> Marches = new List<March>();
        public readonly List<(double at, int country)> Falls = new List<(double, int)>();
        public readonly List<Star> Stars = new List<Star>();

        /// <summary>Whether there is enough to show.</summary>
        public static bool Possible(World w) => w.Chronicle.Complete && w.Chronicle.Takings.Count > 2;

        public Film(World w, int player, Func<int, bool> playable)
        {
            var log = w.Chronicle;
            Player = player;
            // Whoever won with a team has won.
            Winner = w.HasWon(player) ? player : w.Winner >= 0 ? w.Winner : w.Champion;
            first = new int[w.ProvinceCount];
            for (int p = 0; p < first.Length; p++) first[p] = w.FirstOwnerOf(p);
            end = w.Endless && log.Takings.Count > 0 ? log.Takings[log.Takings.Count - 1].Time : Math.Max(1, w.Time);
            WarLength = Math.Min(Longest, Math.Max(Shortest, 8 + log.Takings.Count * .09));

            // Half by the clock, half by what happens.
            int seen = 0;
            for (int i = 0; i <= Steps; i++)
            {
                double t = end * i / Steps;
                while (seen < log.Takings.Count && log.Takings[seen].Time <= t) seen++;
                share[i] = .55 * i / Steps + .45 * seen / Math.Max(1, log.Takings.Count);
            }

            foreach (var t in log.Takings) Takes.Add(new Take { At = SecondOf(t.Time), Province = t.Province, From = t.From, To = t.To, Scene = -1 });
            foreach (var (time, country) in log.Falls) if (playable(country)) Falls.Add((SecondOf(time), country));
            foreach (var h in log.Honours) if (h.Owner == player) Stars.Add(new Star { At = SecondOf(h.Time), Honour = h });
            foreach (var c in log.Clashes)
            {
                double start = SecondOf(c.Start), stop = SecondOf(c.End < 0 ? end : c.End);
                if (c.Size >= 12) Fires.Add(new Fire { Start = start, End = Math.Max(stop, start + .5), Near = c.Near, Size = c.Size });
                foreach (var p in c.Parties) if (p.Owner == player) { Battles++; break; }
            }
            foreach (var t in log.Tracks)
            {
                if (t.Owner != player && t.Size < 5 && !t.Fights) continue;
                double start = SecondOf(t.Start * World.Hour);
                Marches.Add(new March { Start = start, End = Math.Max(SecondOf(t.End * World.Hour), start + .1), Track = t });
            }
            Marches.Sort((a, b) => (a.Track.Owner == player) != (b.Track.Owner == player) ? a.Track.Owner == player ? -1 : 1 : b.Track.Size != a.Track.Size ? b.Track.Size.CompareTo(a.Track.Size) : a.Start.CompareTo(b.Start));
            Choose(log);
        }

        /// <summary>Seconds of the war at a moment of the match.</summary>
        public double SecondOf(double time)
        {
            double k = Math.Max(0, Math.Min(1, time / end)) * Steps;
            int i = Math.Min(Steps - 1, (int)k);
            return (share[i] + (share[i + 1] - share[i]) * (k - i)) * WarLength;
        }

        /// <summary>The moment of the match shown at a second of the war.</summary>
        public double TimeAt(double second)
        {
            double k = second / WarLength;
            int i = 1;
            while (i < Steps && share[i] < k) i++;
            double f = (k - share[i - 1]) / Math.Max(1e-9, share[i] - share[i - 1]);
            return (i - 1 + Math.Max(0, Math.Min(1, f))) / Steps * end;
        }

        /// <summary>Where the film is this long after its first picture.</summary>
        /// <param name="inside">Seconds since the scene began.</param>
        public double WarAt(double t, out Scene scene, out double inside)
        {
            t = Math.Max(0, t - Intro);
            scene = null;
            inside = 0;
            for (int i = 0; i < Scenes.Count; i++)
            {
                double at = Scenes[i].At + i * SceneLength;
                if (t < at) return t - i * SceneLength;
                if (t >= at + SceneLength) continue;
                scene = Scenes[i];
                inside = t - at;
                return scene.At;
            }
            return Math.Min(WarLength, t - Scenes.Count * SceneLength);
        }

        /// <summary>Whether a province has changed hands by now. A staged one does so in its scene, the others when their time comes.</summary>
        /// <param name="t">Seconds since the first picture.</param>
        /// <param name="second">The second of the war shown then.</param>
        public bool Happened(Take take, double t, double second) =>
            take.Staged ? t >= Intro + Scenes[take.Scene].At + take.Scene * SceneLength + TakenAt : take.At <= second;

        public int[] OwnersAt(double second)
        {
            var owners = (int[])first.Clone();
            foreach (var t in Takes)
            {
                if (t.At > second) break;
                owners[t.Province] = t.To;
            }
            return owners;
        }

        /// <summary>The first conquest, the largest battles, the worst defeat and the last blow.</summary>
        void Choose(Chronicle log)
        {
            var all = new List<Scene>();
            foreach (var c in log.Clashes) if (SceneOf(c, log) is { } s) all.Add(s);
            var good = all.FindAll(s => s.Good);
            var bad = all.FindAll(s => !s.Good);
            void Add(Scene s)
            {
                if (s != null && Scenes.Count < MostScenes && !Scenes.Contains(s)) Scenes.Add(s);
            }
            Scene Largest(List<Scene> from)
            {
                Scene best = null;
                foreach (var s in from) if (!Scenes.Contains(s) && (best == null || s.Worth > best.Worth)) best = s;
                return best;
            }
            Add(good.Find(s => s.Ending == Ending.Conquered));
            var ends = Winner == Player ? good : bad;
            Add(ends.FindLast(s => s.Taken));
            var worst = Largest(bad);
            if (worst != null && (worst.clash.Size >= SmallestDefeat || Winner != Player)) Add(worst);
            for (int i = 0; i < MostScenes; i++) Add(Largest(good));
            Scenes.Sort((a, b) => a.clash.End.CompareTo(b.clash.End));
            for (int i = 1; i < Scenes.Count; i++) Scenes[i].At = Math.Max(Scenes[i].At, Scenes[i - 1].At + .02);
            foreach (var s in Scenes)
                if (s.Taken)
                    for (int i = 0; i < Takes.Count; i++)
                        if (Takes[i].Province == s.Province && log.Takings[i].Time == s.clash.End)
                        {
                            var t = Takes[i];
                            t.Scene = Scenes.IndexOf(s);
                            Takes[i] = t;
                        }
        }

        /// <summary>A battle on land that somebody won and the player was part of, or null.</summary>
        Scene SceneOf(Clash c, Chronicle log)
        {
            if (c.OnRoad || c.End < 0 || c.Winner < 0) return null;
            int side = -1;
            foreach (var p in c.Parties) if (p.Owner == Player) side = p.Side;
            if (side < 0) return null;
            var s = new Scene { clash = c, Province = c.Near, At = SecondOf(c.End), Mine = new int[3], Theirs = new int[3], Foe = -1 };
            int most = 0;
            bool won = false;
            foreach (var p in c.Parties)
            {
                var to = p.Side == side ? s.Mine : s.Theirs;
                to[0] += p.Infantry;
                to[1] += p.Tanks;
                to[2] += p.Guns;
                if (p.Side == side) s.MineLeft += p.Left; else s.TheirsLeft += p.Left;
                if (p.Owner == c.Winner) won = p.Side == side;
                if (p.Side == side || p.Brought <= most) continue;
                most = p.Brought;
                s.Foe = p.Owner;
            }
            if (most == 0 || s.Mine[0] + s.Mine[1] + s.Mine[2] == 0) return null;
            int owner = first[c.Near], taker = -1;
            foreach (var t in log.Takings)
            {
                if (t.Time > c.End) break;
                if (t.Province != c.Near) continue;
                if (t.Time == c.End) { taker = t.To; break; }
                owner = t.To;
            }
            if (won) s.TheirsLeft = 0; else s.MineLeft = 0;
            if (won) s.Ending = taker == Player ? Ending.Conquered : owner == Player ? Ending.Defended : Ending.Won;
            else s.Ending = owner == Player && taker >= 0 ? Ending.Lost : Ending.Repelled;
            if (s.Ending == Ending.Lost) s.Foe = taker;
            return s;
        }
    }
}
