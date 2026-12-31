using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Order matches Tools/Art/pack.py. Buildings, the first units and resources follow their rule enums.</summary>
    public enum Icon
    {
        Industry, Barracks, Factory, Airbase, Fort,
        Infantry, Tank, Plane,
        Money, Steel, Oil, Manpower,
        War, Peace, Alliance, Capture, Crown, Hammer,
        /// <summary>Raid is a plane seen from above, nose to the right.</summary>
        Ship, Raid,
        Artillery, AirDefence, Warship,
        Shipyard, Truck,
        /// <summary>Artillery on the road, behind its truck.</summary>
        Towed,
        /// <summary>For battles seen from close up: soldiers one by one, a burnt tank, and units from behind, nose to the upper left.</summary>
        Kneel, Stand, Wreck, TankBack, ArtilleryBack, AirDefenceBack, KneelBack, StandBack,
        /// <summary>Ships from behind, for battles at sea.</summary>
        WarshipBack, ShipBack
    }

    /// <summary>All pictures of the game, cut from two atlases.</summary>
    [CreateAssetMenu(menuName = "Game/Art")]
    public class GameArt : ScriptableObject
    {
        [SerializeField, Tooltip("128x96 hücreler, ülke sırasıyla")] Texture2D flags;
        [SerializeField, Tooltip("256x256 hücreler, Icon sırasıyla")] Texture2D icons;
        [SerializeField] Material spriteMaterial;
        [SerializeField, Tooltip("Ateş ve parlama")] Shader glowShader;
        [SerializeField, Tooltip("Yakındaki savaşlar; gece kararır")] Shader sceneShader;
        [SerializeField, Tooltip("Şehir ışıkları")] Shader lampShader;
        [SerializeField, Tooltip("256x256 hücreler: 16 yön düz, 16 sola, 16 sağa yatık")] Texture2D jets;
        [SerializeField, Tooltip("Tools/Art/tradepack.py çıktısı: 256x256 hücreler, 16 yön TIR, 16 yön yük gemisi")] Texture2D trade;
        [SerializeField, Tooltip("Tools/Art/medalpack.py çıktısı: 256x256 hücreler, onbaşı, çavuş, başçavuş")] Texture2D ranks;
        [SerializeField, Tooltip("Aynı yerden: vitrinin sekiz gözü; boş, bronz, gümüş, altın")] Texture2D[] wells;
        [SerializeField, Tooltip("Ticaret yollarının çizgisi")] Shader tradeShader;
        [SerializeField, Tooltip("Tools/Art/citypack.py çıktısı")] Texture2D city, cityLights;
        [SerializeField] TextAsset cityTable;
        [SerializeField] Shader cityShader;
        [SerializeField, Tooltip("Sürüklenen emrin oku")] Shader arrowShader;
        [SerializeField, Tooltip("Tools/Art/generals.py çıktısı: sütunlar GeneralKind, satırlar Mood, en altta yaralılar")] Texture2D generals;
        [SerializeField, Tooltip("Haritadaki yuvarlak general resmi")] Shader faceShader;

        [SerializeField, Tooltip("Filmdeki yakın savaşların zemini")] Texture2D ground;
        [SerializeField, Tooltip("Ana menünün arkasındaki fotoğraf (Art/Giris/KAYNAK.md)")] Texture2D menuPhoto;
        [SerializeField, Tooltip("Araştırma ağacının köşeleri, dal sırasıyla (Art/Giris/KAYNAK.md)")] Texture2D[] branches;
        [SerializeField, Tooltip("Tools/MapBake/arazi.py çıktısı")] TerrainArt terrain;
        [SerializeField, Tooltip("Tools/Art/livepack.py çıktısı: her resim bir SHEETS sırasında")] Texture2D[] live;
        [SerializeField, Tooltip("Boyanan resimlerin boya resimleri, live.json'daki painted sırasıyla")] Texture2D[] paint;
        [SerializeField, Tooltip("Ülkelerin üniformaları")] Shader uniformShader;
        [SerializeField] TextAsset liveTable;

        // Unity would otherwise bring these back as empty arrays after a recompile.
        [System.NonSerialized] Sprite[] flagSprites;
        [System.NonSerialized] Sprite[] iconSprites;
        [System.NonSerialized] Sprite[] jetSprites;
        [System.NonSerialized] Sprite[] tradeSprites;
        [System.NonSerialized] Sprite[] rankSprites;
        [System.NonSerialized] Sprite[] wellSprites, coinSprites;
        [System.NonSerialized] Material scene;
        [System.NonSerialized] Sprite[] liveSprites;
        [System.NonSerialized] LiveTable liveCells;
        [System.NonSerialized] Material[] uniforms;

        [System.NonSerialized] Dictionary<string, Sprite> citySprites;

        public const int JetTurns = 16;

        public Sprite Flag(int country) => Cut(ref flagSprites, flags, country, 128, 96);
        public Sprite Of(Icon icon) => Cut(ref iconSprites, icons, (int)icon, 256, 256);
        public Sprite Of(Building b) => Of(b == Building.Shipyard ? Icon.Shipyard : Icon.Industry + (int)b);
        public Sprite Of(Unit u) => Of(u <= Unit.Plane ? Icon.Infantry + (int)u : Icon.Artillery + (u - Unit.Artillery));
        public Sprite Of(Rules.Resource r) => Of(Icon.Money + (int)r);

        public Material SpriteMaterial(Texture2D texture) => new(spriteMaterial) { mainTexture = texture };

        /// <summary>A jet heading a sixteenth turn further for every picture, from the right over the top.</summary>
        /// <param name="bank">0 level, 1 into a right turn, 2 into a left one.</param>
        public Sprite Jet(int turn, int bank) => Cut(ref jetSprites, jets, bank * JetTurns + turn, 256, 256);

        /// <summary>A lorry or a freighter, heading a sixteenth turn further against the clock for every picture, from the right.</summary>
        public Sprite Trader(bool ship, int turn) => Cut(ref tradeSprites, trade, (ship ? 16 : 0) + ((turn % 16 + 16) % 16), 256, 256);
        /// <summary>The badge of an army's rank, from 1.</summary>
        public Sprite Badge(int rank) => Cut(ref rankSprites, ranks, rank - 1, 256, 256);

        /// <summary>The well of a medal in the case, with the medal in it or empty.</summary>
        public Sprite Well(Medal m, Grade g) => Part(ref wellSprites, m, g, new Rect(0, 0, 1, 1));
        /// <summary>Only the coin of a medal, for small pictures.</summary>
        public Sprite Coin(Medal m, Grade g) => Part(ref coinSprites, m, g, m == Medal.Air ? new Rect(.25f, .17f, .5f, .5f * 559 / 512) : new Rect(.24f, .13f, .52f, .52f * 559 / 512));

        Sprite Part(ref Sprite[] cache, Medal m, Grade g, Rect part)
        {
            cache ??= new Sprite[Medals.Count * 4];
            ref var sprite = ref cache[(int)g * Medals.Count + (int)m];
            if (sprite) return sprite;
            var sheet = wells[(int)g];
            float w = sheet.width / 2f, h = sheet.height / 4f;
            return sprite = Sprite.Create(sheet, new Rect(((int)m % 2 + part.x) * w, (3 - (int)m / 2 + part.y) * h, part.width * w, part.height * h), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }

        /// <summary>A medal seen from close by. Read when it is needed; whoever shows it gives it back.</summary>
        public Texture2D Close(Medal m, Grade g) => Resources.Load<Texture2D>($"Madalya/{m}-{g}");

        public Material TradeMaterial() => new(tradeShader);

        [System.Serializable]
        class LiveTable
        {
            public float[] ppu;
            public int[] painted;
            public LiveWear[] wear;
            /// <summary>What every country wears.</summary>
            public int[] countries;
            public LiveCell[] cells;
        }

        /// <summary>The clothes of a country, and the paint of what it drives.</summary>
        [System.Serializable]
        class LiveWear
        {
            /// <summary>Which of the pictures of soldiers.</summary>
            public int men;
            public float[] soldier, car;
        }

        [System.Serializable]
        class LiveCell
        {
            public int s;
            public float x, y, w, h, px, py;
        }

        LiveTable Cells => liveCells ??= JsonUtility.FromJson<LiveTable>(liveTable.text);

        /// <summary>A ship in one position, one unit of the models wide per unit of the map.</summary>
        public Sprite Live(Pose pose, int step, float heading) => Live(LiveUnits.Cell(pose, step, heading));

        /// <summary>Shows a tank, soldiers or a gun in the uniform of a country.</summary>
        /// <param name="night">Whether it grows dark at night.</param>
        public void Live(SpriteRenderer rend, Pose pose, int step, float heading, int country, bool night) => Live(rend, LiveUnits.Cell(pose, step, heading), country, night);

        public void Live(SpriteRenderer rend, int cell, int country, bool night)
        {
            int outfit = Cells.countries[country];
            cell = LiveUnits.Dressed(cell, liveCells.wear[outfit].men);
            rend.sprite = Live(cell);
            var material = Uniform(outfit, liveCells.cells[cell].s, night);
            if (rend.sharedMaterial != material) rend.sharedMaterial = material;
        }

        /// <summary>Back to a picture that brings its own colours.</summary>
        public void Undress(SpriteRenderer rend, bool night) => rend.sharedMaterial = Plain(night);

        Material Plain(bool night)
        {
            if (!night) return spriteMaterial;
            if (!scene) scene = SceneMaterial();
            return scene;
        }

        Material Uniform(int outfit, int sheet, bool night)
        {
            int painted = System.Array.IndexOf(liveCells.painted, sheet);
            if (painted < 0) return Plain(night);
            uniforms ??= new Material[liveCells.wear.Length * paint.Length * 2];
            ref var m = ref uniforms[(outfit * paint.Length + painted) * 2 + (night ? 1 : 0)];
            if (m) return m;
            m = new Material(uniformShader);
            m.SetTexture("_Paint", paint[painted]);
            m.SetFloat("_Lift", night ? 0 : 1);
            var wear = liveCells.wear[outfit];
            var from = LiveUnits.IsMen(sheet) ? wear.soldier : wear.car;
            var tones = new Vector4[8];
            for (int i = 0; i < 8; i++) tones[i] = new Vector4(from[i * 3], from[i * 3 + 1], from[i * 3 + 2], 1);
            m.SetVectorArray("_Tones", tones);
            return m;
        }

        public Sprite Live(int cell)
        {
            _ = Cells;
            liveSprites ??= new Sprite[liveCells.cells.Length];
            if (liveSprites[cell]) return liveSprites[cell];
            var c = liveCells.cells[cell];
            return liveSprites[cell] = Sprite.Create(live[c.s], new Rect(c.x, c.y, c.w, c.h), new Vector2(c.px, c.py), liveCells.ppu[c.s], 0, SpriteMeshType.FullRect);
        }

        [System.Serializable]
        class CityTable
        {
            public float ppu;
            public CityCell[] sprites;
        }

        [System.Serializable]
        class CityCell
        {
            public string name;
            public float x, y, w, h, px, py;
            /// <summary>Only for pictures drawn at another scale than the rest.</summary>
            public float ppu;
        }

        /// <summary>A part of a town by its name in Tools/Art/city.py, standing on its middle; null when there is none.</summary>
        public Sprite City(string name)
        {
            // In the editor the list outlives a match, its pictures do not.
            if (citySprites == null || citySprites.TryGetValue(name, out var known) && !known)
            {
                citySprites = new Dictionary<string, Sprite>();
                var table = JsonUtility.FromJson<CityTable>(cityTable.text);
                foreach (var c in table.sprites) citySprites[c.name] = Sprite.Create(city, new Rect(c.x, c.y, c.w, c.h), new Vector2(c.px, c.py), c.ppu > 0 ? c.ppu : table.ppu, 0, SpriteMeshType.FullRect);
            }
            return citySprites.TryGetValue(name, out var sprite) ? sprite : null;
        }

        /// <summary>Towns: dark at night with lit windows.</summary>
        public Material CityMaterial()
        {
            var m = new Material(cityShader) { mainTexture = city };
            m.SetTexture("_Lights", cityLights);
            return m;
        }

        /// <summary>For what stands on the land: it grows dark at night.</summary>
        public Material SceneMaterial(Texture2D texture = null) => new(sceneShader) { mainTexture = texture };
        public Material ArrowMaterial() => new(arrowShader);
        public Texture2D Generals => generals;
        public Texture2D MenuPhoto => menuPhoto;
        public Texture2D Of(Branch b) => branches[(int)b];
        public TerrainArt Terrain => terrain;
        public Texture2D Ground => ground;
        public Material FaceMaterial() => new(faceShader) { mainTexture = generals };

        /// <summary>The part of <see cref="Generals"/> with this face; the grey one is always sad.</summary>
        public static Rect FaceCell(GeneralKind kind, Mood mood, bool grey)
        {
            const float columns = 6, rows = 5;
            return new Rect((int)kind / columns, 1 - ((grey ? 4 : (int)mood) + 1) / rows, 1 / columns, 1 / rows);
        }
        public Material LampMaterial() => new(lampShader);

        /// <summary>Like <see cref="Place"/>, but part of the scene and dark at night.</summary>
        public SpriteRenderer Stand(Sprite sprite, Transform parent, Vector2 at, float size, int order)
        {
            var rend = Place(sprite, parent, at, size, order);
            rend.sharedMaterial = Plain(true);
            return rend;
        }

        /// <summary>Light that is added to what lies below.</summary>
        /// <param name="sprite">For single sprites, which bring their own colour; particles and plain meshes do not.</param>
        public Material GlowMaterial(Texture2D texture, bool sprite = false)
        {
            var m = new Material(glowShader) { mainTexture = texture };
            m.SetFloat("_Sprite", sprite ? 1 : 0);
            return m;
        }

        /// <summary>Adds a sprite one unit wide to the map.</summary>
        public SpriteRenderer Place(Sprite sprite, Transform parent, Vector2 at, float size, int order)
        {
            var go = new GameObject("Simge");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = Vector3.one * size;
            var rend = go.AddComponent<SpriteRenderer>();
            rend.sprite = sprite;
            rend.sharedMaterial = spriteMaterial;
            rend.sortingOrder = order;
            return rend;
        }

        static Sprite Cut(ref Sprite[] cache, Texture2D atlas, int index, int width, int height)
        {
            int columns = atlas.width / width;
            cache ??= new Sprite[columns * (atlas.height / height)];
            if (cache[index]) return cache[index];
            var cell = new Rect(index % columns * width, atlas.height - (index / columns + 1) * height, width, height);
            return cache[index] = Sprite.Create(atlas, cell, new Vector2(.5f, .5f), width, 0, SpriteMeshType.FullRect);
        }

        void OnDisable()
        {
            flagSprites = iconSprites = jetSprites = tradeSprites = rankSprites = wellSprites = coinSprites = null;
            citySprites = null;
            liveSprites = null;
            liveCells = null;
            uniforms = null;
        }
    }
}
