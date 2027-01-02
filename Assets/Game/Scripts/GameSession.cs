using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Runs one match on this device: owns the world and moves its clock.</summary>
    [DefaultExecutionOrder(-10)] // The map must know the match before menus and panels start.
    public class GameSession : MonoBehaviour
    {
        [SerializeField] MapView map;
        [SerializeField, Tooltip("Oyuncunun ülke kodu")] string playerCode = "TUR";
        [SerializeField, Tooltip("Maçın başladığı saat")] int startHour = 8;

        public const double KilometresPerUnit = MatchMap.KilometresPerUnit;
        /// <summary>Real seconds between two saves while a match runs.</summary>
        const float SaveEvery = 30;

        int player;
        Bots bots;
        Difficulty level;
        float nextSave, nextTell;
        /// <summary>Real seconds between two summaries of a running match, and after a declaration of war.</summary>
        const float TellEvery = 120, TellSoon = 3;
        double told;

        public World World { get; private set; }
        public int Player
        {
            get => player;
            set
            {
                player = value;
                map.ShowIconsOf(value);
            }
        }

        /// <summary>Game seconds per real second. Zero pauses.</summary>
        public float Speed { get; set; } = (float)Balance.ClockRate;

        /// <summary>Milliseconds of a picture the match may take before the rest waits, and real seconds the clock may lag behind.</summary>
        const double Budget = 6, MostOwed = .5;
        /// <summary>Game seconds the clock still has to catch up.</summary>
        double owed;

        MatchMaps maps;
        OnlineMatch online;

        /// <summary>Which of the saves this match is.</summary>
        public int Slot { get; private set; }

        /// <summary>A match with friends that runs on the server.</summary>
        public bool WithFriends => online != null;

        void Awake()
        {
            maps = new MatchMaps(LoadMap);
            player = Mathf.Max(0, System.Array.FindIndex(map.Newest.countries, c => c.code == playerCode));
            if (LoadOnline()) return;
            if (GameMenu.Starting) map.Number = GameMenu.NextMap;
            World = NewWorld(map.Number, GameMenu.Level);
            if (GameMenu.Starting) return;
            Slot = SaveFile.Slot;
            var save = SaveFile.Read(Slot);
            if (!Snapshot.Check(save, out int country, out var difficulty)) return;
            int number = maps.Of(save);
            if (number == 0) return;
            try
            {
                map.Number = number;
                World = NewWorld(number, difficulty);
                var brains = MakeBots(World, number, country, difficulty);
                Snapshot.Load(save, World, brains);
                bots = brains;
                player = country;
                level = difficulty;
                Playing = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Kayıt yüklenemedi: " + e.Message);
                map.Number = MatchMaps.Newest;
                World = NewWorld();
            }
        }

        MatchMap LoadMap(int number)
        {
            var data = map.DataOf(number);
            T[] Of<T>(System.Converter<ProvinceData, T> what) => System.Array.ConvertAll(data.provinces, what);
            return new MatchMap(
                System.Array.ConvertAll(data.countries, c => c.playable),
                System.Array.ConvertAll(data.countries, c => c.Share),
                Of(p => p.country), Of(p => p.resource), Of(p => p.capital), Of(p => p.x), Of(p => p.y), Of(p => p.neighbors),
                System.Array.ConvertAll(map.LanesOf(number), l => MatchMap.Lane(l.a, l.b, l.p)),
                System.Array.ConvertAll(data.countries, c => c.code), Of(p => p.name),
                System.Array.ConvertAll(data.countries, c => c.ShareAt(Difficulty.Easy)), System.Array.ConvertAll(data.countries, c => c.guard));
        }

        /// <summary>The match the server has just sent, if there is one.</summary>
        bool LoadOnline()
        {
            var view = Online.TakeView();
            if (view == null) return false;
            try
            {
                World = maps[Online.Match.map].Mirror(view, (Scenario)Online.Match.scenario, (Difficulty)Online.Match.level);
                map.Number = Online.Match.map;
            }
            catch (System.Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException)
            {
                Debug.LogWarning("Sunucudan gelen maç okunamadı: " + e.Message);
                Online.Close();
                return false;
            }
            online = new OnlineMatch(World, Rules.Match.RateOf(Online.Match.quick), Online.Match.country, Online.Match.room);
            player = online.Country;
            Speed = (float)online.Rate;
            Playing = true;
            Online.Ran += online.Hear;
            Online.Resumed += online.Resume;
            Online.Showing = true;
            return true;
        }

        void OnEnable() => Online.MatchReady += Reload;

        void OnDisable() => Online.MatchReady -= Reload;

        void OnDestroy()
        {
            if (online == null) return;
            Online.Ran -= online.Hear;
            Online.Resumed -= online.Resume;
            Online.Showing = false;
        }

        /// <summary>Every match gets a scene of its own.</summary>
        public static void Reload() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);

        /// <summary>
        /// Every order of the player goes through here. Against computers it is carried out at once; with friends it is
        /// checked here and carried out when the server says so, a moment later.
        /// </summary>
        /// <param name="moved">The army on its way, or null when that is not known yet.</param>
        public CommandResult Order(Command command, out Army moved)
        {
            moved = null;
            if (online == null)
            {
                var done = World.Do(command, out moved);
                if (done == CommandResult.Ok) Cloud.Ordered(Time.unscaledTime);
                return done;
            }
            var result = World.Try(command);
            return result == CommandResult.Ok && !Online.Order(command) ? CommandResult.NoConnection : result;
        }

        /// <summary>When the match is due for the cloud.</summary>
        public CloudClock Cloud { get; } = new();

        public CommandResult Order(Command command) => Order(command, out _);

        MedalWatch watch;
        /// <summary>The player has earned a medal, or a better one.</summary>
        public event System.Action<Medal, Grade> Awarded;

        void Start()
        {
            watch = new MedalWatch(World, MedalBox.Mine, () => player);
            watch.Counted += (m, raised) =>
            {
                MedalBox.Keep(raised);
                if (raised) Awarded?.Invoke(m, MedalBox.Mine.GradeOf(m));
            };
            nextTell = Time.unscaledTime + TellEvery;
            World.RelationChanged += (a, b, next) =>
            {
                if (next == Relation.War && (a == player || b == player)) nextTell = Mathf.Min(nextTell, Time.unscaledTime + TellSoon);
            };
            map.Bind(World);
            map.ShowIconsOf(player);
        }

        /// <summary>Provinces to aim for: those that win, or all of them once the match has been won.</summary>
        public int Goal => World.Endless ? World.ProvinceCount : Balance.VictoryProvinces;

        /// <summary>What a scenario changes, or null for a free match.</summary>
        public Plan PlanOf(Scenario scenario, int map = MatchMaps.Newest) => maps[map].PlanOf(scenario);

        World NewWorld() => NewWorld(map.Number, Difficulty.Normal);
        World NewWorld(int number, Difficulty difficulty) => maps[number].NewWorld(Random.Range(1, int.MaxValue / 2), Scenario.Free, difficulty);
        public MapData DataOf(int number) => map.DataOf(number);

        /// <summary>The player takes a country and computers take all the others.</summary>
        /// <param name="slot">Where it is saved from now on.</param>
        public void Begin(int country, Difficulty difficulty, int slot)
        {
            SaveFile.Slot = Slot = slot;
            Player = country;
            level = difficulty;
            bots = MakeBots(World, map.Number, country, difficulty);
            Playing = true;
            Save();
        }

        Bots MakeBots(World world, int number, int country, Difficulty difficulty) =>
            new Bots(world, maps[number].playable, c => c == country, difficulty, Random.Range(1, int.MaxValue));

        /// <summary>Keeps the match for the next time the game is opened. A finished one is kept too: the player may go on with it.</summary>
        public void Save()
        {
            nextSave = Time.unscaledTime + SaveEvery;
            if (Playing && online == null) SaveFile.Write(Slot, Snapshot.Save(World, bots, player, level));
        }

        /// <summary>A match against computers is over, given up or lost: worth a <see cref="MatchReport"/>.</summary>
        public void Tell(World world, int country, Difficulty difficulty, bool going = false)
        {
            for (int number = MatchMaps.Count; number > 0; number--)
            {
                if (maps[number].provinces.Length != world.ProvinceCount) continue;
                MatchReports.Add(MatchReport.Of(world, maps[number], number, c => c == country, difficulty, ReportSource.Device, false, Application.version, going));
                return;
            }
        }

        public void Tell()
        {
            if (Playing && online == null) Tell(World, player, level);
        }

        /// <summary>How the match goes so far, so that what is unfair shows before it is over.</summary>
        void TellOnTheWay()
        {
            nextTell = Time.unscaledTime + TellEvery;
            if (!Playing || online != null || World.Winner >= 0 || World.HasFallen(player) || World.Time - told < World.Hour) return;
            told = World.Time;
            Tell(World, player, level, true);
        }

        /// <summary>Forgets the running match without saving it; another one is about to be loaded.</summary>
        public void Drop() => Playing = false;

        /// <summary>Whether this version of the game can go on with the match.</summary>
        public bool CanRead(byte[] save) => Snapshot.Check(save, out _, out _) && maps.Of(save) > 0;

        /// <summary>A saved match just to look at.</summary>
        /// <param name="data">The map it is played on.</param>
        public World Preview(byte[] save, out int country, out Difficulty difficulty, out MapData data)
        {
            Snapshot.Check(save, out country, out difficulty);
            int number = maps.Of(save);
            data = map.DataOf(number);
            var world = NewWorld(number, difficulty);
            Snapshot.Load(save, world, MakeBots(world, number, country, difficulty));
            return world;
        }

        // Phones close a game in the background without a word, so it is saved on the way there.
        void OnApplicationPause(bool paused)
        {
            if (paused) Save(); else Online.Hurry();
        }

        void OnApplicationQuit() => Save();

        /// <summary>A country has been chosen and the match is on.</summary>
        public bool Playing { get; private set; }
        /// <summary>The menu is open.</summary>
        public bool Paused { get; set; } = true;

        /// <summary>
        /// Moves the clock in small steps and stops when the picture would have to wait. What is left follows in the next
        /// pictures; when the device cannot keep up at all, the clock runs slower instead of the game freezing.
        /// </summary>
        void Advance()
        {
            if (online != null)
            {
                online.Advance(Time.unscaledDeltaTime, Budget);
                return;
            }
            owed = System.Math.Min(owed + Time.unscaledDeltaTime * (double)Speed, MostOwed * Speed);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (owed > 0 && World.Winner < 0 && watch.Elapsed.TotalMilliseconds < Budget)
            {
                double step = System.Math.Min(owed, 60);
                bots.Advance(step);
                owed -= step;
            }
        }

        void Update()
        {
            Online.Tick();
            if (Playing) map.SetClock(World.Time / World.Hour + startHour, Speed);
            else map.StopClock();
            // Friends do not wait while the menu is open.
            if (!Playing || Paused && online == null) return;
            Advance();
            watch.Tick();
            if (online == null && Time.unscaledTime >= nextSave) Save();
            if (Time.unscaledTime >= nextTell) TellOnTheWay();
        }

        public string DayText() => DayText(World.Time);
        public string DayText(double time) => $"{DayOf(time)}. gün";
        public int DayOf(double time) => (int)((time + startHour * World.Hour) / World.Day) + 1;

        public string ClockText() => ClockText(World.Time);

        public string ClockText(double time)
        {
            double t = time + startHour * World.Hour;
            int minutes = (int)(t % World.Day / 60);
            return $"{(int)(t / World.Day) + 1}. Gün  {minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
