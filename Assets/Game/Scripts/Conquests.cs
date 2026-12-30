using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>A province changing hands on screen. The rules are done with it already.</summary>
    public class Conquest
    {
        /// <summary>With a flag, the land waits until the old one is down.</summary>
        const float Lead = 1.95f;
        public const float WaveSeconds = 1.75f, FiguresUntil = 4.6f, RaiseAt = 1.75f, TopAt = 2.62f;

        public int Province, From, To;
        /// <summary>Seen from close up and the player's business: the flags change too.</summary>
        public bool Flag;
        public Vector2 City;
        public float Far, Started;
        internal MeshRenderer old, oldTint, rim, line, shine;
        internal Material oldMaterial, rimMaterial, lineMaterial, shineMaterial;
        internal FlagPole pole;
        internal bool raised, top;

        public float Age => Time.unscaledTime - Started;
        /// <summary>Seconds since the colour began to spread.</summary>
        public float Spread => Flag ? Age - Lead : Age;
        public bool Spreading => Spread < WaveSeconds;

        /// <summary>For the shaders; keep is 1 for what lies outside the wave, -1 for what lies inside.</summary>
        public Vector4 Wave(int keep)
        {
            float e = Mathf.Clamp01(Spread / WaveSeconds);
            return new Vector4(City.x, City.y, Far * 1.25f * (.55f * e + .45f * e * e), keep);
        }

        /// <summary>How much of the stripes of occupied land shows: first the whole province takes the new colour.</summary>
        public float Stripes => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.75f, 3.55f, Spread));
        public bool Done => Flag ? Age > 5.8f : Spread > 3.6f;
    }

    /// <summary>Lets the colour of a captured province spread from its city and, from close up, changes the flag there.</summary>
    public class Conquests
    {
        /// <summary>At once, and when the land of a whole country falls to or from the player.</summary>
        const int Most = 4, MostOwn = 8;
        const float FarthestZoom = 9;

        static readonly Color Gold = new(1, .72f, .12f), GoldCore = new(1, .94f, .72f), Red = new(1, .23f, .125f), RedCore = new(1, .815f, .74f);

        readonly MapData data;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly MapLabels labels;
        readonly BattleStages stages;
        readonly Camera cam;

        public readonly List<Conquest> Active = new();
        public int Viewer { get; set; }
        /// <summary>The lines on the map have to be drawn anew.</summary>
        public event Action Changed;
        /// <summary>The colour has reached every border of the province.</summary>
        public event Action<Conquest> Settled;
        /// <summary>The moment to be heard: the new flag goes up, or at once where none is shown.</summary>
        public event Action<int, int> Taken;
        /// <summary>This province looks as it should from now on.</summary>
        public event Action<int> Ended;
        /// <summary>The new flag is at the top; true when it is the player's.</summary>
        public event Action<bool> Counted;

        public Conquests(MapData data, MapDraw draw, GameArt art, MapLabels labels, BattleStages stages, Camera cam)
        {
            this.data = data;
            this.draw = draw;
            this.art = art;
            this.labels = labels;
            this.stages = stages;
            this.cam = cam;
            stages.Held = p => Of(p) is { Flag: true } c && c.Age < Conquest.FiguresUntil;
        }

        public Conquest Of(int province)
        {
            foreach (var c in Active) if (c.Province == province) return c;
            return null;
        }

        /// <summary>Provinces the player's count includes although their flag is still on the way up; negative for losses.</summary>
        public int Pending
        {
            get
            {
                int sum = 0;
                foreach (var c in Active) if (c.Flag && !c.top) sum += c.To == Viewer ? 1 : -1;
                return sum;
            }
        }

        /// <param name="before">How the land looked until now.</param>
        /// <param name="tint">The colour along the border of the country that held it.</param>
        public void Begin(int province, int from, int to, Mesh mesh, Bounds bounds, Material before, Material tint, Color color)
        {
            if (Of(province) is { } running) End(running);
            bool mine = from == Viewer || to == Viewer;
            float zoom = cam.orthographicSize;
            Vector2 eye = MapTurn.In(cam.transform.position), middle = MapTurn.In(bounds.center), size = bounds.extents, half = new(zoom * cam.aspect, zoom);
            if (MapTurn.Turned) size = Vector2.one * size.magnitude;
            bool seen = zoom < FarthestZoom && Mathf.Abs(middle.x - eye.x) < half.x + size.x && Mathf.Abs(middle.y - eye.y) < half.y + size.y;
            if (!seen || Active.Count >= (mine ? MostOwn : Most))
            {
                Taken?.Invoke(from, to);
                return;
            }
            if (Active.Count >= Most) End(Active[0]);

            var p = data.provinces[province];
            Vector2 city = new(p.x, p.y), stands = MapTurn.In(city);
            var c = new Conquest { Province = province, From = from, To = to, City = city, Started = Time.unscaledTime };
            foreach (var ring in p.rings)
                for (int i = 0; i < ring.p.Length; i += 2) c.Far = Mathf.Max(c.Far, (new Vector2(ring.p[i], ring.p[i + 1]) - city).magnitude);
            c.Flag = mine && stages.Near && Mathf.Abs(stands.x - eye.x) < half.x && Mathf.Abs(stands.y - eye.y) < half.y;

            Color rim = to == Viewer ? Gold : from == Viewer ? Red : Color.Lerp(color, Color.white, .3f);
            Color core = to == Viewer ? GoldCore : from == Viewer ? RedCore : Color.Lerp(color, Color.white, .7f);
            c.oldMaterial = new Material(before);
            c.oldMaterial.EnableKeyword("_WAVE");
            c.oldMaterial.renderQueue = before.renderQueue + 1;
            c.old = Layer("Eski renk", mesh, c.oldMaterial, MapDraw.OrderLand);
            c.oldTint = Layer("Eski kenar rengi", mesh, tint, MapDraw.OrderTint);
            c.rimMaterial = draw.Fill(rim, 0, 0);
            c.rimMaterial.EnableKeyword("_WAVE");
            c.rimMaterial.SetColor("_Stripe", core);
            c.rimMaterial.SetFloat("_Mask", 0);
            c.rim = Layer("Yayılan kenar", mesh, c.rimMaterial, MapDraw.OrderSelect + 1);
            if (mine)
            {
                var strip = new StripBuilder();
                foreach (var ring in p.rings) strip.Add(ring.p, -1, 1, true);
                c.lineMaterial = draw.Line(rim, new Color(rim.r, rim.g, rim.b, 0), .05f, 2, 1, 0, UnityEngine.Rendering.BlendOp.Add);
                c.line = Layer("Parlayan sınır", strip.Build("Parlayan sınır"), c.lineMaterial, MapDraw.OrderWire + 1);
                c.shineMaterial = draw.Fill(rim, 0, 0);
                c.shineMaterial.SetFloat("_Mask", 0);
                c.shine = Layer("Parıltı", mesh, c.shineMaterial, MapDraw.OrderSelect);
            }
            if (c.Flag)
            {
                c.pole = new FlagPole(stages.Root, art, stands, from, to);
                labels.SetBare(province, true);
            }
            else Taken?.Invoke(from, to);
            Active.Add(c);
            Show(c);
            Changed?.Invoke();
        }

        MeshRenderer Layer(string name, Mesh mesh, Material material, int order) => draw.Add(name, mesh, material, order).GetComponent<MeshRenderer>();

        public void Tick()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var c = Active[i];
                Show(c);
                if (c.Flag) Hoist(c);
                if (c.Done) End(c);
            }
        }

        void Show(Conquest c)
        {
            if (c.old)
            {
                if (c.Spreading)
                {
                    c.oldMaterial.SetVector("_Wave", c.Wave(1));
                    c.rimMaterial.SetVector("_Wave", c.Wave(1));
                    float e = Mathf.Clamp01(c.Spread / Conquest.WaveSeconds);
                    c.rim.enabled = c.Spread > 0;
                    c.rimMaterial.SetFloat("_Rim", Mathf.Max(.01f, 1 - e * .35f));
                }
                else
                {
                    DropWave(c);
                    Settled?.Invoke(c);
                }
            }
            if (!c.line) return;
            float shine = Mathf.InverseLerp(1.35f, 1.6f, c.Spread) * (1 - Mathf.InverseLerp(1.75f, 2.7f, c.Spread));
            c.line.enabled = c.shine.enabled = shine > 0;
            if (shine <= 0) return;
            var color = c.lineMaterial.color;
            color.a = shine;
            c.lineMaterial.color = color;
            color.a = .13f * shine;
            c.shineMaterial.color = color;
        }

        void Hoist(Conquest c)
        {
            float t = c.Age;
            var city = MapTurn.In(c.City);
            c.pole.Place(city);
            c.pole.Tick(t);
            if (!c.raised && t > Conquest.RaiseAt)
            {
                c.raised = true;
                if (stages.Near) stages.Effects.Dust(city, 10, 44);
                Taken?.Invoke(c.From, c.To);
            }
            if (c.top || t <= Conquest.TopAt) return;
            c.top = true;
            bool won = c.To == Viewer;
            if (stages.Near)
            {
                stages.Effects.Flash(c.pole.Top + new Vector2(.29f, -.22f), 480, .9f, won ? new Color(1, .87f, .55f, .7f) : new Color(1, .38f, .24f, .7f));
                if (won) stages.Effects.Sparks(c.pole.Top, 34, 260, true);
            }
            Counted?.Invoke(won);
        }

        void End(Conquest c)
        {
            // Whoever is cut short still counts and is heard.
            if (c.Flag && !c.raised) Taken?.Invoke(c.From, c.To);
            if (c.Flag && !c.top) Counted?.Invoke(c.To == Viewer);
            Active.Remove(c);
            Ended?.Invoke(c.Province);
            if (c.old)
            {
                DropWave(c);
                Changed?.Invoke();
            }
            if (c.line)
            {
                Object.Destroy(c.line.GetComponent<MeshFilter>().sharedMesh);
                Object.Destroy(c.line.gameObject);
                Object.Destroy(c.shine.gameObject);
                Object.Destroy(c.lineMaterial);
                Object.Destroy(c.shineMaterial);
            }
            if (c.pole == null) return;
            c.pole.Remove();
            labels.SetBare(c.Province, false);
        }

        static void DropWave(Conquest c)
        {
            Object.Destroy(c.old.gameObject);
            Object.Destroy(c.oldTint.gameObject);
            Object.Destroy(c.rim.gameObject);
            Object.Destroy(c.oldMaterial);
            Object.Destroy(c.rimMaterial);
            c.old = c.oldTint = c.rim = null;
        }
    }

    /// <summary>The old flag comes down, the new one goes up. Lengths are in points, 178 to the pole.</summary>
    class FlagPole
    {
        /// <summary>Seconds after which the cloth looks the same again, and a moment at which it flies from the top.</summary>
        public const float Loop = 2 * Mathf.PI / 7.5f, Flying = 3;
        const float Point = .00644f, Height = 178, Width = 104, Tall = Width * .68f, Way = Height - Tall - 14;
        const int Parts = 24, Order = BattleEffects.Above + 50;

        static Sprite metal, disc;
        static Material cloth;

        readonly Transform root;
        readonly GameArt art;
        readonly int from, to;
        readonly List<(SpriteRenderer picture, Color color)> pieces = new();
        readonly Mesh mesh;
        readonly GameObject flag;
        readonly Vector3[] verts = new Vector3[Parts * 2 + 2];
        readonly Vector2[] uvs = new Vector2[Parts * 2 + 2];
        readonly Color[] shades = new Color[Parts * 2 + 2];
        int shown = -1;

        public Vector2 Top { get; private set; }

        public void Place(Vector2 city)
        {
            root.localPosition = city + new Vector2(0, -8 * Point);
            Top = (Vector2)root.localPosition + new Vector2(0, Height * Point);
        }

        public FlagPole(Transform parent, GameArt art, Vector2 city, int from, int to)
        {
            this.art = art;
            this.from = from;
            this.to = to;
            if (!metal)
            {
                metal = BattleEffects.Cut(Metal());
                disc = BattleEffects.Cut(BattleEffects.Disc());
            }
            if (!cloth) cloth = art.SpriteMaterial(art.Flag(0).texture);
            root = new GameObject("Bayrak direği").transform;
            root.SetParent(parent, false);
            Place(city);

            Piece(disc, 15, -3, 58, 13, 0, new Color(0, 0, 0, .3f));
            Piece(metal, 0, Height / 2, 6.4f, Height, 1, Color.white);
            Piece(disc, 0, 0, 29, 13, 2, new Color(.31f, .29f, .25f));
            Piece(disc, 0, 3, 24, 11, 3, new Color(.47f, .44f, .38f));
            Piece(disc, 0, Height + 4, 13, 13, 4, new Color(.9f, .74f, .33f));

            mesh = new Mesh { name = "Bayrak" };
            mesh.MarkDynamic();
            flag = new GameObject("Bayrak");
            flag.transform.SetParent(root, false);
            flag.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = flag.AddComponent<MeshRenderer>();
            rend.sharedMaterial = cloth;
            rend.sortingOrder = Order + 5;
            Tick(0);
        }

        void Piece(Sprite sprite, float x, float y, float width, float height, int order, Color color)
        {
            var picture = art.Place(sprite, root, new Vector2(x, y), 1, Order + order);
            var size = sprite.bounds.size;
            picture.transform.localScale = new Vector3(width / size.x, height / size.y, 1);
            pieces.Add((picture, color));
        }

        static float Ramp(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        public void Tick(float t)
        {
            float alpha = Ramp(t, 0, .25f) * (1 - Ramp(t, 5.5f, 5.75f));
            root.localScale = Vector3.one * (Point * (1 - Ramp(t, 5.2f, 5.75f) * .8f));
            foreach (var (picture, color) in pieces) picture.color = new Color(color.r, color.g, color.b, color.a * alpha);

            float down = Ramp(t, .8f, 1.6f), up = Ramp(t, Conquest.RaiseAt, 2.65f), low;
            down = down * down * (3 - 2 * down);
            up = 1 - (1 - up) * (1 - up) * (1 - up);
            bool fresh = t > 1.68f;
            low = Way * (fresh ? 1 - up : down);
            Wave(fresh ? to : from, t, low, alpha * (fresh ? Ramp(t, 1.68f, 1.85f) : 1 - Ramp(t, 1.45f, 1.65f)));
        }

        void Wave(int country, float t, float low, float alpha)
        {
            for (int i = 0; i <= Parts; i++)
            {
                float u = (float)i / Parts, swing = Mathf.Sin(u * 7 - t * 7.5f) * u, bend = Mathf.Cos(u * 7 - t * 7.5f) * u;
                float x = 3 + u * Width * .97f, y = Height - 4 - low - swing * Width * .075f - u * Width * .03f;
                verts[i * 2] = new Vector3(x, y - Tall);
                verts[i * 2 + 1] = new Vector3(x, y);
                float shade = bend > 0 ? 1 : 1 + bend * .38f;
                shades[i * 2] = shades[i * 2 + 1] = new Color(shade, shade, shade, alpha);
            }
            mesh.vertices = verts;
            mesh.colors = shades;
            if (shown == country) return;
            var sprite = art.Flag(country);
            var r = sprite.rect;
            float w = sprite.texture.width, h = sprite.texture.height;
            for (int i = 0; i <= Parts; i++)
            {
                float x = Mathf.Lerp(r.xMin + 1, r.xMax - 1, (float)i / Parts) / w;
                uvs[i * 2] = new Vector2(x, (r.yMin + 1) / h);
                uvs[i * 2 + 1] = new Vector2(x, (r.yMax - 1) / h);
            }
            mesh.uv = uvs;
            if (shown < 0)
            {
                var tris = new int[Parts * 6];
                for (int i = 0; i < Parts; i++)
                {
                    int a = i * 2, k = i * 6;
                    (tris[k], tris[k + 1], tris[k + 2], tris[k + 3], tris[k + 4], tris[k + 5]) = (a, a + 1, a + 3, a, a + 3, a + 2);
                }
                mesh.triangles = tris;
                mesh.bounds = new Bounds(new Vector3(Width / 2, Height / 2), new Vector3(Width * 2, Height * 2, 1));
            }
            shown = country;
        }

        /// <summary>A round bar with light on its left.</summary>
        static Texture2D Metal()
        {
            const int n = 16;
            var pixels = new Color[n * n];
            Color dark = new(.4f, .41f, .39f), bright = new(.92f, .91f, .87f);
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % n + .5f) / n;
                pixels[i] = Color.Lerp(dark, bright, x < .4f ? x / .4f : 1 - (x - .4f) / .6f);
            }
            return BattleEffects.Make("Direk", n, pixels);
        }

        public void Remove()
        {
            Object.Destroy(mesh);
            Object.Destroy(root.gameObject);
        }
    }
}
