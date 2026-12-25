using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>The whole map as the film of a match shows it: owners, spreading conquests, armies on the march and fires. It has its own camera.</summary>
    public class FilmMap
    {
        public const int Layer = 31;
        const int Track = 160, MostArmies = 46;
        const int OrderSea = 0, OrderLand = 2, OrderSpread = 3, OrderLine = 5, OrderFire = 20, OrderArmy = 30;
        static readonly Color Sea = Hex("#1a2f47"), Outside = Hex("#2b2c29"), Shore = Hex("#33597a"), Neutral = Hex("#8d8670"), Line = Hex("#15191a"), Own = Hex("#f0b93c"), Shine = new(1, .89f, .59f);

        /// <summary>One conquest running over its province.</summary>
        class Spread
        {
            public MeshFilter fill, rim;
            public Material fillMaterial, rimMaterial;
            public int take = -1;
            public float near, far;
        }

        class Piece
        {
            public Transform root;
            public SpriteRenderer picture, rim, plate, muzzle, blast;
            public TextMeshPro count;
            public int shown = -1;
        }

        readonly MapData data;
        readonly MapView map;
        readonly GameArt art;
        readonly Shader shader;
        readonly GameObject root;
        readonly Camera cam;
        readonly Transform fires;
        readonly Mesh land, provinceLines, countryLines, ownLines;
        readonly Color[] landColors;
        readonly Color32[] provinceColors, countryColors, ownColors;
        readonly int[] firstVertex, firstPoint;
        readonly Color[] tints;
        readonly List<Spread> spreads = new();
        readonly List<Piece> pieces = new();
        readonly List<SpriteRenderer> glows = new();
        readonly List<Vector2> placed = new();
        readonly List<int> running = new();
        readonly Vector3[] track = new Vector3[Track + 1];
        static Sprite glow, plate, rimPlate;
        readonly Material glowMaterial;

        Film film;
        int[] owners;
        int[] drawn;
        bool[] applied;

        public Camera Camera => cam;

        public FilmMap(MapData data, MapView map, GameArt art, Shader shader)
        {
            (this.data, this.map, this.art, this.shader) = (data, map, art, shader);
            root = new GameObject("Film haritası");
            var eye = new GameObject("Film kamerası") { layer = Layer };
            eye.transform.SetParent(root.transform, false);
            eye.transform.localPosition = new Vector3(0, 0, -10);
            cam = eye.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sea;
            cam.cullingMask = 1 << Layer;
            cam.allowMSAA = true;

            Add("Uzak kara", MapMeshes.Fill("Uzak kara", data.backVerts, data.backTris), Make(Outside, 0), OrderSea);
            var coast = new StripBuilder();
            var all = new StripBuilder();
            firstPoint = new int[data.borders.Length + 1];
            for (int i = 0; i < data.borders.Length; i++)
            {
                var b = data.borders[i];
                if (b.b < 0) coast.Add(b.p, -1, 1, false);
                all.Add(b.p, -1, 1, false);
                firstPoint[i + 1] = firstPoint[i] + (b.p.Length >= 4 ? b.p.Length : 0);
            }
            Add("Kıyı", coast.Build("Kıyı"), Make(Shore, 4.5f), OrderSea + 1);

            firstVertex = new int[data.provinces.Length + 1];
            land = Land();
            landColors = new Color[land.vertexCount];
            Add("Kara", land, Make(Color.white, 0, 1), OrderLand);
            provinceLines = all.Build("Eyaletler");
            countryLines = Object.Instantiate(provinceLines);
            ownLines = Object.Instantiate(provinceLines);
            provinceColors = new Color32[provinceLines.vertexCount];
            countryColors = new Color32[provinceColors.Length];
            ownColors = new Color32[provinceColors.Length];
            foreach (var m in new[] { provinceLines, countryLines, ownLines }) m.MarkDynamic();
            Add("Eyalet sınırları", provinceLines, Make(new Color(0, 0, 0, .3f), .6f, 1), OrderLine);
            Add("Ülke sınırları", countryLines, Make(Line, 1.3f, 1), OrderLine + 1);
            Add("Kendi sınırın", ownLines, Make(Own, 2.2f, 1), OrderLine + 2);

            tints = System.Array.ConvertAll(data.countries, c => c.playable ? Hex(c.color) : Neutral);
            if (!glow) glow = BattleEffects.Cut(BattleEffects.Paint("Film ateşi", 64, d => d < .3f ? Color.Lerp(new Color(1, .92f, .7f), new Color(1, .55f, .16f), d / .3f) : Color.Lerp(new Color(1, .55f, .16f), Color.black, Mathf.Sqrt((d - .3f) / .7f))));
            glowMaterial = art.GlowMaterial(glow.texture, true);
            if (!plate) plate = Plate(0);
            if (!rimPlate) rimPlate = Plate(3);
            fires = new GameObject("Ateşler").transform;
            fires.SetParent(root.transform, false);
            root.SetActive(false);
        }

        public Color TintOf(int country) => tints[country];

        /// <summary>Ready for this film, from its first picture.</summary>
        public void Open(Film next)
        {
            film = next;
            Rewind();
            FindTrack();
            root.SetActive(true);
        }

        public void Rewind()
        {
            owners = film.OwnersAt(-1);
            drawn = new int[owners.Length];
            System.Array.Fill(drawn, -1);
            applied = new bool[film.Takes.Count];
            running.Clear();
            foreach (var s in spreads) Release(s);
        }

        public void Close() => root.SetActive(false);

        public Vector2 PointOf(int province) => new(data.provinces[province].x, data.provinces[province].y);

        // ---- The camera follows the player's land ----

        void FindTrack()
        {
            var bounds = System.Array.ConvertAll(data.provinces, p => new Rect());
            for (int p = 0; p < bounds.Length; p++)
            {
                var b = map.MeshOf(p).bounds;
                bounds[p] = new Rect(b.min, b.size);
            }
            var now = new Vector3(7, -5, 60);
            bool any = false;
            for (int i = 0; i <= Track; i++)
            {
                var own = film.OwnersAt(System.Math.Min(film.WarLength, i * film.WarLength / Track + 1.2));
                Rect box = default;
                bool found = false;
                for (int p = 0; p < own.Length; p++)
                {
                    if (own[p] != film.Player) continue;
                    box = found ? Rect.MinMaxRect(Mathf.Min(box.xMin, bounds[p].xMin), Mathf.Min(box.yMin, bounds[p].yMin), Mathf.Max(box.xMax, bounds[p].xMax), Mathf.Max(box.yMax, bounds[p].yMax)) : bounds[p];
                    found = true;
                }
                if (found)
                {
                    var goal = new Vector3(box.center.x, box.center.y, Mathf.Clamp(Mathf.Max(box.width * 1.5f, box.height * 1.75f * 16 / 9), 40, 82));
                    now = any ? Vector3.Lerp(now, goal, .055f) : goal;
                    any = true;
                }
                track[i] = now;
            }
        }

        static readonly Vector3 Whole = new(7, -5, 96);

        /// <summary>Half the height of the picture for a width meant for a screen of 16 to 9.</summary>
        float Half(float width)
        {
            float a = cam.aspect;
            return a >= 16 / 9f ? width * 9 / 32 : width / (2 * a) * Mathf.Lerp(.6f, 1, Mathf.InverseLerp(.46f, 16 / 9f, a));
        }

        // ---- One picture ----

        /// <param name="t">Seconds since the first picture.</param>
        /// <param name="near">0 the whole front, 1 inside the scene.</param>
        /// <param name="end">0 to 1 as the end card comes.</param>
        public void Draw(float t, float second, Scene scene, float near, float end)
        {
            float k = Mathf.Clamp(second / (float)film.WarLength * Track, 0, Track - .001f), inn = 1 - Mathf.SmoothStep(0, 1, t / (float)Film.Intro);
            var c = Vector3.Lerp(track[(int)k], track[(int)k + 1], k - (int)k);
            c = Vector3.Lerp(Vector3.Lerp(c, Whole, inn), Whole, end * .85f);
            if (scene != null)
            {
                float width = Mathf.Exp(Mathf.Lerp(Mathf.Log(c.z), Mathf.Log(9), near)), f = (c.z - width) / (c.z - 9);
                Vector2 at = PointOf(scene.Province);
                c = new Vector3(Mathf.Lerp(c.x, at.x, f), Mathf.Lerp(c.y, at.y, f), width);
            }
            float half = Half(c.z);
            cam.orthographicSize = half;
            // The strip of power covers the lower edge.
            cam.transform.localPosition = new Vector3(c.x, c.y - half * .062f * (1 - near), -10);

            Take(t, second);
            Paint();
            float unit = half / 450 * Mathf.Min(1, cam.aspect);
            Armies(t, second, unit, Mathf.Lerp(1.15f, .85f, (c.z - 40) / 45), (1 - Mathf.SmoothStep(0, 1, near * 2.2f)) * (1 - end) * Mathf.SmoothStep(0, 1, (t - 1.1f) / .6f));
            Burn(t, second, unit, (1 - near) * (1 - end));
        }

        /// <summary>Provinces change hands: a staged one at once, the others with a wave of colour.</summary>
        void Take(float t, float second)
        {
            for (int i = 0; i < applied.Length; i++)
            {
                var take = film.Takes[i];
                if (take.At > second + .05) break;
                if (applied[i] || !film.Happened(take, t, second)) continue;
                applied[i] = true;
                owners[take.Province] = take.To;
                foreach (var old in spreads) if (old.take >= 0 && film.Takes[old.take].Province == take.Province) Release(old);
                if (!take.Staged) Begin(i, take);
            }
            running.Clear();
            foreach (var s in spreads)
            {
                if (s.take < 0) continue;
                var take = film.Takes[s.take];
                float q = (second - (float)take.At) / (float)Film.SpreadLength;
                if (q >= 1) { Release(s); continue; }
                running.Add(take.Province);
                var wave = s.fillMaterial.GetVector(WaveId);
                wave.z = Mathf.Lerp(s.near, s.far, Mathf.SmoothStep(0, 1, q));
                s.fillMaterial.SetVector(WaveId, wave);
                s.rimMaterial.SetVector(WaveId, new Vector4(wave.x, wave.y, wave.z, 1));
                s.rimMaterial.SetFloat(RimId, Mathf.Max(.01f, .9f * (1 - q)));
            }
        }

        static readonly int WaveId = Shader.PropertyToID("_Wave"), RimId = Shader.PropertyToID("_Rim");

        void Begin(int index, Film.Take take)
        {
            var s = spreads.Find(x => x.take < 0);
            if (s == null)
            {
                spreads.Add(s = new Spread { fillMaterial = map.WaveFill(), rimMaterial = map.WaveFill() });
                s.fill = Add("Yayılma", null, s.fillMaterial, OrderSpread);
                s.rim = Add("Yayılma kenarı", null, s.rimMaterial, OrderSpread + 1);
            }
            s.take = index;
            var from = PointOf(take.Province);
            foreach (int n in data.provinces[take.Province].neighbors)
                if (owners[n] == take.To) { from = PointOf(n); break; }
            var mesh = map.MeshOf(take.Province);
            var b = mesh.bounds;
            float far = new Vector2(Mathf.Max(from.x - b.min.x, b.max.x - from.x), Mathf.Max(from.y - b.min.y, b.max.y - from.y)).magnitude * 1.17f;
            float near = new Vector2(Mathf.Max(b.min.x - from.x, from.x - b.max.x, 0), Mathf.Max(b.min.y - from.y, from.y - b.max.y, 0)).magnitude * .9f;
            s.fillMaterial.color = tints[take.To];
            s.fillMaterial.SetVector(WaveId, new Vector4(from.x, from.y, near, -1));
            s.near = near;
            s.far = far;
            s.rimMaterial.color = Shine;
            s.rimMaterial.SetColor("_Stripe", Color.white);
            s.fill.sharedMesh = s.rim.sharedMesh = mesh;
            s.fill.gameObject.SetActive(true);
            s.rim.gameObject.SetActive(true);
        }

        static void Release(Spread s)
        {
            s.take = -1;
            s.fill.gameObject.SetActive(false);
            s.rim.gameObject.SetActive(false);
        }

        /// <summary>Land and lines follow the owners; only what changed is written anew.</summary>
        void Paint()
        {
            bool changed = false;
            for (int p = 0; p < owners.Length; p++)
            {
                // Under a wave the old colour stays.
                if (owners[p] == drawn[p] || drawn[p] >= 0 && running.Contains(p)) continue;
                var color = tints[owners[p]].linear;
                for (int v = firstVertex[p]; v < firstVertex[p + 1]; v++) landColors[v] = color;
                drawn[p] = owners[p];
                changed = true;
            }
            if (changed) land.SetColors(landColors);
            int sum = 17;
            foreach (int o in owners) sum = sum * 31 + o;
            if (sum == lines) return;
            lines = sum;
            var on = new Color32(255, 255, 255, 255);
            var off = new Color32(255, 255, 255, 0);
            for (int i = 0; i < data.borders.Length; i++)
            {
                var b = data.borders[i];
                bool inner = b.b >= 0 && owners[b.a] == owners[b.b], mine = b.a >= 0 && owners[b.a] == film.Player, theirs = b.b >= 0 && owners[b.b] == film.Player;
                for (int v = firstPoint[i]; v < firstPoint[i + 1]; v++)
                {
                    provinceColors[v] = inner ? on : off;
                    countryColors[v] = inner ? off : on;
                    ownColors[v] = mine != theirs ? on : off;
                }
            }
            provinceLines.SetColors(provinceColors);
            countryLines.SetColors(countryColors);
            ownLines.SetColors(ownColors);
        }

        int lines;

        // ---- Armies ----

        void Armies(float t, float second, float unit, float scale, float alpha)
        {
            placed.Clear();
            int used = 0;
            Vector2 eye = cam.transform.localPosition;
            float high = cam.orthographicSize * 1.05f, wide = high * cam.aspect;
            if (alpha > .01f)
                foreach (var m in film.Marches)
                {
                    if (second < m.Start || second >= m.End) continue;
                    var a = m.Track;
                    float q = Mathf.Lerp((float)a.First, (float)a.Last, (second - (float)m.Start) / (float)(m.End - m.Start));
                    Vector2 from = PointOf(a.From), to = PointOf(a.To), at = Vector2.Lerp(from, to, q);
                    if (Mathf.Abs(at.x - eye.x) > wide || Mathf.Abs(at.y - eye.y) > high) continue;
                    float w = (58 + Mathf.Min(26, a.Size * .9f)) * scale * unit * (a.Troop == Troop.Ship ? 1.25f : 1);
                    if (Taken(at, w)) continue;
                    placed.Add(at);
                    if (used == pieces.Count) pieces.Add(NewPiece(used));
                    Show(pieces[used++], a, at, w, t, to.x < from.x, alpha);
                    if (used == MostArmies) break;
                }
            for (int i = 0; i < pieces.Count; i++) if (pieces[i].root.gameObject.activeSelf != i < used) pieces[i].root.gameObject.SetActive(i < used);
        }

        bool Taken(Vector2 at, float w)
        {
            foreach (var p in placed) if (Mathf.Abs(p.x - at.x) < w * .62f && Mathf.Abs(p.y - at.y) < w * .55f) return true;
            return false;
        }

        void Show(Piece p, Track a, Vector2 at, float w, float t, bool left, float alpha)
        {
            bool moves = a.From != a.To, foot = a.Troop == Troop.Infantry;
            var icon = a.Troop switch { Troop.Ship => Icon.Ship, Troop.Tanks => Icon.Tank, Troop.Guns => moves ? Icon.Towed : Icon.Artillery, _ => moves && a.Size > 6 ? Icon.Truck : Icon.Infantry };
            float side = left ? -1 : 1, beat = t + a.From * .37f + a.Owner * .61f;
            p.root.localPosition = at;
            p.root.localScale = Vector3.one * w;
            p.picture.sprite = art.Of(icon);
            p.picture.flipX = left;
            p.picture.transform.localPosition = new Vector3(0, .2f + (moves && foot ? Mathf.Abs(Mathf.Sin(beat * 11)) * .045f : 0));
            p.picture.color = new Color(1, 1, 1, alpha);
            p.rim.color = Clear(a.Owner == film.Player ? Shine : Line, alpha);
            p.plate.color = Clear(tints[a.Owner] * .92f, alpha);
            if (p.shown != a.Size)
            {
                p.shown = a.Size;
                p.count.SetText("{0}", a.Size);
            }
            p.count.color = new Color(1, 1, 1, alpha);
            p.muzzle.enabled = p.blast.enabled = a.Fights;
            if (!a.Fights) return;
            p.muzzle.transform.localPosition = new Vector3(side * .42f, .24f);
            p.muzzle.color = Color.white * ((1 - beat * 7 % 1) * alpha);
            float shell = beat * 3;
            p.blast.transform.localPosition = new Vector3(side * .9f, ((int)shell * 37 % 10 - 5) * .02f);
            p.blast.color = Color.white * ((int)shell % 3 == 0 ? (1 - shell % 1) * alpha : 0);
        }

        Piece NewPiece(int index)
        {
            int order = OrderArmy + index * 6;
            var p = new Piece { root = new GameObject("Film ordusu").transform };
            p.root.SetParent(root.transform, false);
            p.picture = art.Place(art.Of(Icon.Tank), p.root, Vector2.zero, 1, order);
            p.rim = art.Place(rimPlate, p.root, new Vector2(0, -.26f), .52f, order + 1);
            p.plate = art.Place(plate, p.root, new Vector2(0, -.26f), .52f, order + 2);
            p.count = MapLabels.Text("", p.root, 1.75f, Color.white);
            p.count.transform.localPosition = new Vector3(0, -.26f);
            p.count.sortingOrder = order + 3;
            p.muzzle = Glow(p.root, .6f, order + 4);
            p.blast = Glow(p.root, 1, order + 5);
            foreach (var x in p.root.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layer;
            return p;
        }

        // ---- Fires ----

        void Burn(float t, float second, float unit, float alpha)
        {
            int used = 0;
            if (alpha > .01f)
                foreach (var f in film.Fires)
                {
                    if (second < f.Start || second > f.End + .35) continue;
                    float left = alpha * (1 - Mathf.SmoothStep(0, 1, (second - (float)f.End) / .35f));
                    if (used == glows.Count) glows.Add(Glow(fires, 1, OrderFire));
                    var g = glows[used++];
                    g.enabled = true;
                    g.transform.localPosition = PointOf(f.Near);
                    g.transform.localScale = Vector3.one * ((24 + Mathf.Sqrt(f.Size) * 6.8f) * unit * (1 + .18f * Mathf.Sin(t * 31 + f.Near)) * left);
                    g.color = Color.white * (.75f * left);
                }
            for (int i = used; i < glows.Count; i++) glows[i].enabled = false;
        }

        SpriteRenderer Glow(Transform parent, float size, int order)
        {
            var g = art.Place(glow, parent, Vector2.zero, size, order);
            g.sharedMaterial = glowMaterial;
            g.gameObject.layer = Layer;
            return g;
        }

        // ---- Parts ----

        /// <param name="grow">Pixels more on every side.</param>
        static Sprite Plate(int grow)
        {
            const int w = 128, h = 64;
            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                var q = new Vector2(Mathf.Abs(i % w + .5f - w / 2) - (50 + grow - 9), Mathf.Abs(i / w + .5f - h / 2) - (21 + grow - 9));
                float d = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - 9;
                pixels[i] = new Color(1, 1, 1, Mathf.Clamp01(.5f - d));
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Film plakası", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(pixels);
            t.Apply(true, true);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), w, 0, SpriteMeshType.FullRect);
        }

        Mesh Land()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int p = 0; p < data.provinces.Length; p++)
            {
                var province = data.provinces[p];
                int start = firstVertex[p] = verts.Count;
                for (int i = 0; i < province.verts.Length; i += 2) verts.Add(new Vector3(province.verts[i], province.verts[i + 1]));
                foreach (int i in province.tris) tris.Add(start + i);
            }
            firstVertex[^1] = verts.Count;
            var mesh = new Mesh { name = "Film karası", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.MarkDynamic();
            return mesh;
        }

        MeshFilter Add(string label, Mesh mesh, Material material, int order)
        {
            var go = new GameObject(label) { layer = Layer };
            go.transform.SetParent(root.transform, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.sortingOrder = order;
            return filter;
        }

        Material Make(Color color, float pixels, float vertex = 0)
        {
            var m = new Material(shader) { color = color };
            m.SetColor("_Edge", color);
            m.SetFloat("_Pixels", pixels);
            m.SetFloat("_Mode", 0);
            m.SetFloat("_Vertex", vertex);
            return m;
        }

        static Color Clear(Color c, float alpha) => new(c.r, c.g, c.b, alpha);
        static Color Hex(string code) => ColorUtility.TryParseHtmlString(code, out var color) ? color : Color.magenta;
    }
}
