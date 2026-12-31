using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>The pictures and shaders of the land itself; see Tools/MapBake/arazi.py.</summary>
    [Serializable]
    public class TerrainArt
    {
        [SerializeField] Shader land, edge, tint, sea;
        [SerializeField] Texture2D terrain, cover, grain, fields, scar;
        [SerializeField, Tooltip("Tools/MapBake/deniz.py çıktısı")] Texture2D shore, wave;
        [SerializeField, Tooltip("Bütün dünyanın resimleri; aynı araçlar \"dunya\" ile çizer")] Texture2D worldTerrain, worldCover, worldShore;

        [NonSerialized] Sprite scarSprite;

        /// <summary>What the pictures cover: the lower left corner and the size, as in Tools/MapBake.</summary>
        static readonly Vector4 Europe = new(-33, -48, 78, 78), World = new(-73, -27, 146, 73);

        /// <summary>All countries share the same pictures.</summary>
        public void Load(bool world)
        {
            Shader.SetGlobalTexture("_Terrain", world ? worldTerrain : terrain);
            Shader.SetGlobalTexture("_Cover", world ? worldCover : cover);
            Shader.SetGlobalTexture("_Grain", grain);
            Shader.SetGlobalTexture("_Fields", fields);
            Shader.SetGlobalTexture("_SeaShore", world ? worldShore : shore);
            Shader.SetGlobalVector("_MapSquare", world ? World : Europe);
            Shader.SetGlobalTexture("_SeaWave", wave);
        }

        static Material Make(Shader shader, int stencil)
        {
            var m = new Material(shader);
            m.SetFloat("_Ref", stencil);
            return m;
        }

        /// <summary>Light along the coast, dark far out; waves and foam from close up.</summary>
        public Material Sea() => new(sea);

        public Material Land(Color color, int stencil, bool known = true)
        {
            var m = Make(land, stencil);
            Shade(m, color, known);
            return m;
        }

        public static void Shade(Material land, Color color, bool known)
        {
            land.color = color;
            land.SetFloat("_Known", known ? 1 : 0);
        }

        /// <summary>How far the colour of a country reaches in from its border.</summary>
        public Material Edge(int stencil) => Make(edge, stencil);

        public static void ShadeEdge(Material edge, bool known)
        {
            edge.SetFloat("_Strength", known ? .66f : .46f);
            edge.SetFloat("_Pixels", known ? 62 : 30);
        }

        /// <summary>Lays the colour where the edge asks for it.</summary>
        public Material Tint(int stencil) => Make(tint, stencil);

        public Texture2D ScarPicture => scar;
        public Sprite Scar => scarSprite ? scarSprite : scarSprite = BattleEffects.Cut(scar);
    }

    /// <summary>Roads between neighbouring cities, from the middle distance on.</summary>
    public class Roads
    {
        const float Longest = 9, Farthest = 12, Clear = 7.5f;
        const int Bends = 16;

        readonly Material dark, light;
        readonly MeshRenderer[] layers;
        float shown = -1;

        public Roads(MapData data, MapDraw draw, LandMask mask)
        {
            var strip = new StripBuilder();
            var p = new float[(Bends + 1) * 2];
            for (int a = 0; a < data.provinces.Length; a++)
                foreach (int b in data.provinces[a].neighbors)
                    if (b > a && Lay(data.provinces[a], data.provinces[b], a, b, p, mask)) strip.Add(p, -1, 1, false, 1);
            var mesh = strip.Build("Yollar");
            dark = MapDraw.Ground(draw.Line(new Color(.141f, .122f, .086f), .017f, 1.3f));
            light = MapDraw.Ground(draw.Line(new Color(.66f, .604f, .47f), .0105f, .65f));
            light.renderQueue = dark.renderQueue + 1;
            layers = new[] { draw.Add("Yollar", mesh, dark, MapDraw.OrderRoad).GetComponent<MeshRenderer>(), draw.Add("Yol yüzü", mesh, light, MapDraw.OrderRoad).GetComponent<MeshRenderer>() };
        }

        /// <summary>x, y pairs along the road from one city to its neighbour, or straight where none is drawn.</summary>
        public static float[] Between(MapData data, LandMask mask, int from, int to)
        {
            int a = Mathf.Min(from, to), b = Mathf.Max(from, to);
            var p = new float[(Bends + 1) * 2];
            if (!Lay(data.provinces[a], data.provinces[b], a, b, p, mask))
                for (int i = 0; i <= Bends; i++)
                    (p[i * 2], p[i * 2 + 1]) = (Mathf.Lerp(data.provinces[a].x, data.provinces[b].x, (float)i / Bends), Mathf.Lerp(data.provinces[a].y, data.provinces[b].y, (float)i / Bends));
            if (from == a) return p;
            var back = new float[p.Length];
            for (int i = 0; i <= Bends; i++) (back[i * 2], back[i * 2 + 1]) = (p[(Bends - i) * 2], p[(Bends - i) * 2 + 1]);
            return back;
        }

        /// <summary>A gentle bend from city to city; false when it would lead over water.</summary>
        static bool Lay(ProvinceData from, ProvinceData to, int a, int b, float[] p, LandMask mask)
        {
            float dx = to.x - from.x, dy = to.y - from.y, length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length > Longest || length < .01f) return false;
            for (int i = 0; i <= Bends; i++)
            {
                float u = (float)i / Bends, side = Mathf.Sin(u * Mathf.PI) * length * .09f * (Mathf.Sin(u * 7 + a) * .6f + (Chance(a, b) - .5f) * 1.6f);
                var at = new Vector2(from.x + dx * u - dy / length * side, from.y + dy * u + dx / length * side);
                if (!mask.IsLand(at)) return false;
                (p[i * 2], p[i * 2 + 1]) = (at.x, at.y);
            }
            return true;
        }

        /// <summary>Always the same for the same two numbers.</summary>
        internal static float Chance(int a, int b) => Mathf.Repeat(Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5f, 1);

        public void Tick(float zoom)
        {
            float alpha = .8f * Mathf.InverseLerp(Farthest, Clear, zoom);
            if (Mathf.Approximately(alpha, shown)) return;
            shown = alpha;
            foreach (var layer in layers) layer.enabled = alpha > 0;
            Fade(dark, alpha);
            Fade(light, alpha);
        }

        static void Fade(Material m, float alpha)
        {
            var c = m.color;
            c.a = alpha;
            m.color = c;
        }
    }

    /// <summary>The ground stays black and torn where armies fought, for some days of the match.</summary>
    public class Scars
    {
        const double Lasts = 3 * World.Day;
        const float Size = 1.05f, Farthest = 5.5f;
        const int Most = 40;

        class Scar
        {
            public int province;
            public double since;
            public SpriteRenderer picture;
        }

        readonly GameArt art;
        readonly Transform root;
        readonly Material material;
        readonly List<Scar> scars = new();
        World world;

        /// <summary>Where a battle in this province is fought.</summary>
        public Func<int, Vector2> Field = _ => default;

        public Scars(GameArt art, Transform parent)
        {
            this.art = art;
            root = new GameObject("Savaş izleri").transform;
            root.SetParent(parent, false);
            material = art.SceneMaterial(art.Terrain.ScarPicture);
        }

        public void Bind(World match)
        {
            world = match;
            world.BattleEnded += (battle, _) => { if (battle.Province >= 0) Leave(battle.Province); };
        }

        void Leave(int province)
        {
            var scar = scars.Find(s => s.province == province);
            if (scar == null)
            {
                if (scars.Count >= Most) Remove(0);
                scar = new Scar { province = province, picture = art.Place(art.Terrain.Scar, root, Field(province), 1, MapDraw.OrderScar) };
                scar.picture.sharedMaterial = material;
                scar.picture.transform.localScale = new Vector3(Size, Size * .72f, 1);
                scar.picture.flipX = province % 2 > 0;
                scars.Add(scar);
            }
            scar.since = world.Time;
        }

        void Remove(int i)
        {
            UnityEngine.Object.Destroy(scars[i].picture.gameObject);
            scars.RemoveAt(i);
        }

        public void Tick(float zoom)
        {
            bool near = zoom < Farthest;
            if (root.gameObject.activeSelf != near) root.gameObject.SetActive(near);
            for (int i = scars.Count - 1; i >= 0; i--)
            {
                float left = 1 - (float)((world.Time - scars[i].since) / Lasts);
                if (left <= 0) Remove(i);
                else if (near) scars[i].picture.color = new Color(1, 1, 1, Mathf.Sqrt(left));
            }
        }
    }
}
