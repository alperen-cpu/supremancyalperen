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

        const double KilometresPerUnit = 100;
        /// <summary>Real seconds between two saves while a match runs.</summary>
        const float SaveEvery = 30;

        int player;
        Bots bots;
        Difficulty level;
        float nextSave;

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

        void Awake()
        {
            var data = map.Data;
            var specs = Balance.Distribute(
                System.Array.ConvertAll(data.provinces, p => p.country),
                System.Array.ConvertAll(data.provinces, p => (Rules.Resource)p.resource),
                System.Array.ConvertAll(data.countries, c => c.playable));
            for (int i = 0; i < specs.Length; i++)
            {
                var p = data.provinces[i];
                specs[i].x = p.x * KilometresPerUnit;
                specs[i].y = p.y * KilometresPerUnit;
                specs[i].neighbors = p.neighbors;
                specs[i].capital = p.capital;
                (specs[i].infantry, specs[i].tanks) = Balance.StartingArmy(data.countries[p.country].playable, p.capital);
            }
            var lanes = System.Array.ConvertAll(map.Lanes, l => new SeaLane(l.a, l.b, System.Array.ConvertAll(l.p, v => v * KilometresPerUnit)));
            World NewWorld() => new World(data.countries.Length, specs, lanes);
            World = NewWorld();
            player = Mathf.Max(0, System.Array.FindIndex(data.countries, c => c.code == playerCode));
            if (GameMenu.Starting) return;
            var save = SaveFile.Read();
            if (!Snapshot.Check(save, out int country, out var difficulty) || !Snapshot.Fits(save, World)) return;
            try
            {
                var brains = MakeBots(country, difficulty);
                Snapshot.Load(save, World, brains);
                bots = brains;
                player = country;
                level = difficulty;
                Playing = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Kayıt yüklenemedi: " + e.Message);
                World = NewWorld();
            }
        }

        void Start()
        {
            map.Bind(World);
            World.MatchWon += _ => SaveFile.Delete();
            map.ShowIconsOf(player);
        }

        /// <summary>The player takes a country and computers take all the others.</summary>
        public void Begin(int country, Difficulty difficulty)
        {
            Player = country;
            level = difficulty;
            bots = MakeBots(country, difficulty);
            Playing = true;
            Save();
        }

        Bots MakeBots(int country, Difficulty difficulty) =>
            new Bots(World, System.Array.ConvertAll(map.Data.countries, c => c.playable), c => c == country, difficulty, Random.Range(1, int.MaxValue));

        /// <summary>Keeps the match for the next time the game is opened. A finished one is not kept.</summary>
        public void Save()
        {
            nextSave = Time.unscaledTime + SaveEvery;
            if (Playing && World.Winner < 0) SaveFile.Write(Snapshot.Save(World, bots, player, level));
        }

        // Phones close a game in the background without a word, so it is saved on the way there.
        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnApplicationQuit() => Save();

        /// <summary>A country has been chosen and the match is on.</summary>
        public bool Playing { get; private set; }
        /// <summary>The menu is open.</summary>
        public bool Paused { get; set; } = true;

        void Update()
        {
            if (!Playing || Paused) return;
            bots.Advance(Time.unscaledDeltaTime * (double)Speed);
            if (Time.unscaledTime >= nextSave) Save();
        }

        public string ClockText() => ClockText(World.Time);

        public string ClockText(double time)
        {
            double t = time + startHour * World.Hour;
            int minutes = (int)(t % World.Day / 60);
            return $"{(int)(t / World.Day) + 1}. Gün  {minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
