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
        [SerializeField, Tooltip("Tools/Art/livepack.py çıktısı: tank, asker, top, gemi")] Texture2D[] live;
        [SerializeField] TextAsset liveTable;

        // Unity would otherwise bring these back as empty arrays after a recompile.
        [System.NonSerialized] Sprite[] flagSprites;
        [System.NonSerialized] Sprite[] iconSprites;
        [System.NonSerialized] Sprite[] jetSprites;
        [System.NonSerialized] Material scene;
        [System.NonSerialized] Sprite[] liveSprites;
        [System.NonSerialized] LiveTable liveCells;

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

        [System.Serializable]
        class LiveTable
        {
            public float[] ppu;
            public LiveCell[] cells;
        }

        [System.Serializable]
        class LiveCell
        {
            public int s;
            public float x, y, w, h, px, py;
        }

        /// <summary>A tank, soldier, gun or ship in one position, one unit of the models wide per unit of the map.</summary>
        public Sprite Live(Pose pose, int step, float heading) => Live(LiveUnits.Cell(pose, step, heading));

        public Sprite Live(int cell)
        {
            liveCells ??= JsonUtility.FromJson<LiveTable>(liveTable.text);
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
        }

        /// <summary>A part of a town by its name in Tools/Art/city.py, standing on its middle; null when there is none.</summary>
        public Sprite City(string name)
        {
            // In the editor the list outlives a match, its pictures do not.
            if (citySprites == null || citySprites.TryGetValue(name, out var known) && !known)
            {
                citySprites = new Dictionary<string, Sprite>();
                var table = JsonUtility.FromJson<CityTable>(cityTable.text);
                foreach (var c in table.sprites) citySprites[c.name] = Sprite.Create(city, new Rect(c.x, c.y, c.w, c.h), new Vector2(c.px, c.py), table.ppu, 0, SpriteMeshType.FullRect);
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
            if (!scene) scene = SceneMaterial();
            rend.sharedMaterial = scene;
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
            flagSprites = iconSprites = jetSprites = null;
            citySprites = null;
            liveSprites = null;
            liveCells = null;
        }
    }
}
