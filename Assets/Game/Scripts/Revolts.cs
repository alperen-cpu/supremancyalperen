using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>
    /// Restless cities: a masked rebel in a ring that fills until they rise, from close up the people in the streets and the barricade
    /// from which they shoot, and the crowd around the flag of a country that has come back.
    /// </summary>
    public class Revolts
    {
        /// <summary>How large the pictures of the city atlas are drawn.</summary>
        const float People = .32f, Fighters = .36f;
        const float From = .2f, Small = .6f, Astray = 1.3f, Farthest = 13, RingSize = .115f, Least = .27f, Most = 1.5f;
        /// <summary>How large the frame of Tools/Art/revoltpack.py is drawn, and where its groove is then.</summary>
        const float FrameSize = .975f, GrooveFrom = .925f, GrooveTo = 1.045f;
        const int Steps = 24, Order = MapDraw.OrderText + 3, OrderFront = MapDraw.OrderText + 12;

        static readonly Color Gold = new(1, .8f, .2f), Red = new(1, .2f, .13f), Ink = new(.055f, .075f, .086f), Burning = new(1, .66f, .6f);
        /// <summary>Where in the crowd somebody holds a flag, from the feet of its middle.</summary>
        static readonly Vector2[] Bearers = { new(-.37f, 1.28f), new(.52f, 1.3f) };
        static readonly Vector2[] Fires = { new(-1.15f, .2f), new(-.2f, .02f), new(.8f, -.42f) };

        class Ring
        {
            public Transform root;
            public MeshFilter arc;
            public MeshRenderer line;
            public SpriteRenderer frame;
            public int step = -1;
            /// <summary>Beside its city, in map units: where it belongs, and where it is on the way there.</summary>
            public Vector2 spot, at;
            /// <summary>Smaller where there is little room, and behind the armies where there is none.</summary>
            public float share = 1, drawn = 1;
            public UnityEngine.Rendering.SortingGroup group;
        }

        class Scene
        {
            public Transform root;
            public readonly List<Transform> crowds = new(), flags = new();
            public Transform rebels, plate;
            public TextMeshPro count;
            public FlagPole pole;
            public Transform mast;
            public float nextShot;
            public int kind;
        }

        readonly World world;
        readonly MapData data;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly Transform parent, stage;
        readonly Cities cities;
        readonly MapArmies armies;
        readonly BattleEffects effects;
        readonly Material crowdMaterial, gold, red, ink, plateRed;
        readonly Mesh plate, rim;
        readonly Sprite wood = BattleEffects.Cut(Texture2D.whiteTexture);
        readonly Dictionary<int, Ring> rings = new();
        readonly Dictionary<int, Scene> scenes = new();
        /// <summary>Paper in the air over cities with an agent.</summary>
        readonly Dictionary<int, Transform> papers = new();
        /// <summary>The rings that have found their place.</summary>
        readonly List<Rect> settled = new();
        /// <summary>The armies have moved: the rings look for room again.</summary>
        bool crowded = true;
        double clock;
        float moved;

        public int Viewer { get; set; }
        /// <summary>The signs of cities that are to be seen.</summary>
        public IReadOnlyList<Rect> Names = System.Array.Empty<Rect>();

        public Revolts(World world, MapData data, MapDraw draw, GameArt art, Transform parent, Night night, Cities cities, MapArmies armies)
        {
            (this.world, this.data, this.draw, this.art, this.parent, this.cities, this.armies) = (world, data, draw, art, parent, cities, armies);
            armies.Tidied += () => crowded = true;
            stage = new GameObject("İsyanlar").transform;
            stage.SetParent(parent, false);
            stage.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = Order;
            effects = new BattleEffects(stage, art, night);
            crowdMaterial = art.CityMaterial();
            Material Plain(Color c) => draw.Fill(c, 0, 0);
            (gold, red, ink, plateRed) = (Plain(Gold), Plain(Red), Plain(Ink), Plain(new Color(.46f, .086f, .07f)));
            plate = MapArmies.Plate(8, 3, .55f);
            rim = MapArmies.Plate(8.6f, 3.6f, .75f);
        }

        /// <summary>Whether the player is told how the people of this city feel.</summary>
        public static bool Shown(World world, int viewer, int province) =>
            world.Knows(viewer, world.OwnerOf(province)) && (world.InRevolt(province) || world.UnrestOf(province) >= From || world.InciterOf(province) >= 0);

        Vector2 Center(int p) => MapTurn.In(new(data.provinces[p].x, data.provinces[p].y));

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin) => effects.Turn(spin);

        public void Tick(float zoom, Vector2 eye, float aspect)
        {
            if (world.Time != clock) moved = Time.unscaledTime;
            clock = world.Time;
            bool near = zoom < MapLabels.CloseFrom, search = crowded;
            crowded = false;
            if (search) settled.Clear();
            for (int p = 0; p < world.ProvinceCount; p++)
            {
                bool ring = Shown(world, Viewer, p) && (zoom < Farthest || world.OwnerOf(p) == Viewer);
                var c = Center(p) - eye;
                bool here = Mathf.Abs(c.x) < zoom * aspect + 1.5f && Mathf.Abs(c.y) < zoom + 1.5f, known = world.Knows(Viewer, world.OwnerOf(p));
                // Those out of sight look for room when they come into view.
                if (ring) Circle(p, zoom, search && here);
                else if (rings.Remove(p, out var old))
                {
                    Object.Destroy(old.arc.sharedMesh);
                    Object.Destroy(old.root.gameObject);
                }
                int kind = !here || !known ? 0 : world.InRevolt(p) ? near ? 2 : 0 : world.UnrestOf(p) >= Balance.Restless || world.InciterOf(p) >= 0 ? near ? 1 : 0 : world.Rejoices(p) ? 3 : 0;
                Leaflets(p, near && here && known && world.InciterOf(p) >= 0);
                scenes.TryGetValue(p, out var s);
                if (s != null && s.kind != kind)
                {
                    s.pole?.Remove();
                    Object.Destroy(s.root.gameObject);
                    scenes.Remove(p);
                    s = null;
                }
                if (kind == 0) continue;
                s ??= scenes[p] = Raise(p, kind);
                Play(p, s, near);
            }
        }

        // ---- The ring ----

        void Circle(int p, float zoom, bool search)
        {
            bool fresh = !rings.TryGetValue(p, out var r);
            if (fresh)
            {
                r = rings[p] = new Ring { root = new GameObject("Huzursuz " + data.provinces[p].name).transform };
                r.root.SetParent(parent, false);
                r.group = r.root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                r.frame = art.Place(art.City("isyan-cerceve"), r.root, Vector2.zero, FrameSize, 0);
                r.arc = draw.Add("Halka", null, gold, 1, r.root);
                r.line = r.arc.GetComponent<MeshRenderer>();
                art.Place(art.City("isyan-yuz"), r.root, Vector2.zero, FrameSize, 2);
            }
            bool rises = world.InRevolt(p);
            int step = rises ? Steps : Mathf.Clamp(Mathf.RoundToInt((float)world.UnrestOf(p) * Steps), 1, Steps);
            if (step != r.step)
            {
                r.step = step;
                Object.Destroy(r.arc.sharedMesh);
                r.arc.sharedMesh = Arc(step);
            }
            r.line.sharedMaterial = rises ? red : gold;
            r.frame.color = rises ? Burning : Color.white;
            float size = Mathf.Clamp(zoom * RingSize, Least, Most) * MapLabels.Grow;
            if (search || fresh) Settle(p, r, size);
            float ease = fresh ? 1 : 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime);
            r.at = Vector2.Lerp(r.at, r.spot, ease);
            r.drawn = Mathf.Lerp(r.drawn, r.share, ease);
            r.root.localPosition = Center(p) + r.at;
            r.root.localScale = Vector3.one * (size * r.drawn / 2 * (rises ? 1 + .07f * Mathf.Sin(Time.unscaledTime * 6) : 1));
        }

        /// <summary>Finds a place beside the city where the ring covers no army, their numbers least of all.</summary>
        void Settle(int p, Ring r, float size)
        {
            var city = Center(p);
            // Armies stand above the name unless the town does; then it moves to the left.
            bool left = armies.StandsAt(p) && !cities.ArmyAside(p);
            var usual = (left ? new Vector2(-1.25f, .35f) : new Vector2(0, .72f)) * size;
            float unit = armies.LabelUnit, least = float.MaxValue;
            Rect best = default;
            foreach (float share in Shares)
            {
                float round = size * share * .56f, side = 4.6f * unit + round, high = (MapArmies.Bottom + 1.85f) * unit;
                for (int i = 0; i < Ways; i++)
                {
                    var spot = i switch
                    {
                        0 => usual * share, 1 => new Vector2(-side, high), 2 => new Vector2(side, high), 3 => new Vector2(-side, 0), 4 => new Vector2(side, 0),
                        5 => new Vector2(0, 7 * unit + round), 6 => new Vector2(0, -round), 7 => new Vector2(-round, -round), _ => new Vector2(round, -round)
                    };
                    // Rather small than beside another city.
                    if (spot.magnitude > Astray * MapLabels.Grow) continue;
                    // The corners of its box are empty.
                    float half = round * .86f;
                    var box = new Rect(city + spot - Vector2.one * half, Vector2.one * (2 * half));
                    float lost = 2 * Lost(box, armies.Covered) + Lost(box, Names) + Lost(box, settled);
                    if (lost >= least) continue;
                    (least, best, r.spot, r.share) = (lost, box, spot, share);
                    if (lost <= 0) break;
                }
                if (least <= 0) break;
            }
            settled.Add(best);
            r.group.sortingOrder = Lost(best, armies.Covered) > 0 ? Order : OrderFront;
        }

        const int Ways = 9;
        static readonly float[] Shares = { 1, Small };

        static float Lost(Rect box, IReadOnlyList<Rect> others)
        {
            float lost = 0;
            for (int i = 0; i < others.Count; i++)
            {
                var o = others[i];
                if (o.Overlaps(box)) lost += (Mathf.Min(box.xMax, o.xMax) - Mathf.Max(box.xMin, o.xMin)) * (Mathf.Min(box.yMax, o.yMax) - Mathf.Max(box.yMin, o.yMin));
            }
            return lost;
        }

        /// <summary>Pieces of a band from the top, clockwise; they lie in the groove of the frame.</summary>
        static Mesh Arc(int steps)
        {
            const float gap = .1f;
            var verts = new Vector3[steps * 4];
            var tris = new int[steps * 6];
            for (int i = 0; i < steps; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    float a = 2 * Mathf.PI * (i + (k < 2 ? gap : 1 - gap)) / Steps, far = k % 2 == 0 ? GrooveFrom : GrooveTo;
                    verts[4 * i + k] = new Vector3(Mathf.Sin(a), Mathf.Cos(a)) * far;
                }
                new[] { 4 * i, 4 * i + 1, 4 * i + 3, 4 * i, 4 * i + 3, 4 * i + 2 }.CopyTo(tris, 6 * i);
            }
            var mesh = new Mesh { name = "Halka", vertices = verts, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- The streets ----

        Transform Picture(string name, Transform under, int order, bool turned = false)
        {
            var rend = art.Place(art.City(name), under, Vector2.zero, 1, order);
            rend.sharedMaterial = crowdMaterial;
            rend.flipX = turned;
            return rend.transform;
        }

        Scene Raise(int p, int kind)
        {
            var s = new Scene { kind = kind, root = new GameObject("Sokak " + data.provinces[p].name).transform };
            s.root.SetParent(stage, false);
            if (kind == 1)
                for (int i = 0; i < 2; i++)
                {
                    var crowd = Picture("halk", s.root, 10 * i, i == 0);
                    s.crowds.Add(crowd);
                    foreach (var b in Bearers) s.flags.Add(Flag(crowd, i == 0 ? new Vector2(-b.x, b.y) : b, world.FirstOwnerOf(p), 10 * i + 1));
                }
            else if (kind == 2)
            {
                s.rebels = Picture("isyanci", s.root, 0);
                s.plate = new GameObject("Tabela").transform;
                s.plate.SetParent(s.root, false);
                draw.Add("Çerçeve", rim, red, 20, s.plate);
                draw.Add("Zemin", plate, plateRed, 21, s.plate);
                var dark = draw.Add("Kare", MapArmies.Plate(2.9f, 2.1f, .1f), ink, 22, s.plate).transform;
                dark.localPosition = new Vector3(-2.1f, 0);
                art.Place(art.City("isyan-yuz"), s.plate, new Vector2(-2.1f, .15f), 1.3f, 23);
                s.count = MapLabels.Text("", s.plate, 32, Color.white);
                s.count.fontStyle = FontStyles.Bold;
                s.count.rectTransform.localPosition = new Vector3(1.7f, 0);
                s.count.sortingOrder = 24;
            }
            else
            {
                s.crowds.Add(Picture("dirilis", s.root, 0));
                var pole = new GameObject("Direk").transform;
                pole.SetParent(s.root, false);
                s.mast = pole;
                s.pole = new FlagPole(pole, art, Vector2.zero, world.OwnerOf(p), world.OwnerOf(p));
            }
            return s;
        }

        /// <summary>What the agent has printed sails down over the houses, clear of the name of the city.</summary>
        void Leaflets(int p, bool shown)
        {
            papers.TryGetValue(p, out var all);
            if (!shown)
            {
                if (!all) return;
                Object.Destroy(all.gameObject);
                papers.Remove(p);
                return;
            }
            if (!all)
            {
                all = papers[p] = new GameObject("Bildiriler " + data.provinces[p].name).transform;
                all.SetParent(stage, false);
                for (int i = 0; i < Papers; i++)
                {
                    var sheet = art.Stand(wood, all, Vector2.zero, 1, 40 + 2 * i);
                    sheet.color = new Color(.97f, .95f, .86f);
                    var head = art.Stand(wood, sheet.transform, new Vector2(0, .38f), 1, 41 + 2 * i);
                    head.transform.localScale = new Vector3(1, .24f, 1);
                    head.color = new Color(.85f, .16f, .1f);
                }
            }
            float now = Time.unscaledTime, k = cities.ScaleOf(p);
            all.localPosition = Center(p);
            for (int i = 0; i < Papers; i++)
            {
                // Every sheet has its own place, pace and turn, always the same ones.
                float a = Mathf.Repeat(i * .618f + p * .37f, 1), b = Mathf.Repeat(i * .414f + p * .71f, 1);
                float t = Mathf.Repeat(now / (5 + 3 * b) + a, 1), side = i % 2 == 0 ? -1 : 1;
                var sheet = all.GetChild(i);
                sheet.localPosition = new Vector2(side * (.45f + .95f * b) + .12f * Mathf.Sin(now * 1.7f + i * 2.1f), Mathf.Lerp(1.15f, -.1f, t)) * k;
                sheet.localRotation = Quaternion.Euler(0, 0, 40 * Mathf.Sin(now * 1.9f + i * 1.3f));
                float size = .085f * k * Mathf.Clamp01(8 * Mathf.Min(t, 1 - t));
                sheet.localScale = new Vector3(size * (.35f + .65f * Mathf.Abs(Mathf.Cos(now * 2.3f + i))), size * 1.35f, 1);
            }
        }

        const int Papers = 20;

        /// <summary>A flag somebody in the crowd holds up; turns around the hand.</summary>
        Transform Flag(Transform crowd, Vector2 at, int country, int order)
        {
            var hand = new GameObject("Bayrak").transform;
            hand.SetParent(crowd, false);
            hand.localPosition = at;
            var stick = art.Stand(wood, hand, new Vector2(0, .2f), 1, order);
            stick.transform.localScale = new Vector3(.035f, .75f, 1);
            stick.color = new Color(.36f, .27f, .17f);
            art.Stand(art.Flag(country), hand, new Vector2(.31f, .36f), .6f, order + 1);
            return hand;
        }

        /// <summary>A place beside the city; on the other side of it where the turned map has water there.</summary>
        Vector2 Dry(int p, Vector2 at, Vector2 instead) => MapTurn.Turned && !cities.Within(p, Center(p) + at) && cities.Within(p, Center(p) + instead) ? instead : at;

        void Play(int p, Scene s, bool near)
        {
            float now = Time.unscaledTime, k = cities.ScaleOf(p);
            bool running = now - moved < .3f;
            float below = near && cities.ArmyAside(p) ? -1 : 1;
            s.root.localPosition = Center(p);
            if (s.kind == 1)
            {
                // Angrier people jump higher.
                float anger = Mathf.InverseLerp((float)Balance.Restless, 1, (float)world.UnrestOf(p));
                for (int i = 0; i < s.crowds.Count; i++)
                {
                    float jump = Mathf.Abs(Mathf.Sin(now * (3.2f + i * .4f) + p + i * 1.7f));
                    float side = i == 0 ? -1 : 1;
                    s.crowds[i].localPosition = Dry(p, new Vector2(.72f * side, below * (i == 0 ? .16f : .22f)) * k, new Vector2(-1.3f * side, -.35f * below) * k);
                    float size = People * k * (i == 0 ? .85f : 1) * (.85f + .15f * anger);
                    s.crowds[i].localScale = new Vector3(size, size * (1 + (.02f + .035f * anger) * jump), 1);
                }
                for (int i = 0; i < s.flags.Count; i++) s.flags[i].localRotation = Quaternion.Euler(0, 0, 9 * Mathf.Sin(now * 2.6f + i * 1.9f + p));
            }
            else if (s.kind == 2) Fight(p, s, now, k, below, running);
            else
            {
                // Above the plate of their army, or where it would stand.
                var at = armies.PlaceOf(p, world.OwnerOf(p), out float unit) ?? Center(p) + new Vector2(0, below < 0 ? 2.2f * unit - armies.Below(p) : -2.8f * unit);
                float size = Mathf.Max(3.1f * unit, near ? .34f * k : 0);
                s.root.localPosition = at + new Vector2(0, 6.2f * unit);
                s.root.localScale = Vector3.one * size;
                // Below its town the flag must not reach the name.
                s.mast.localScale = Vector3.one * (below < 0 ? 1.25f : 2.1f);
                s.crowds[0].localScale = new Vector3(1, 1 + .03f * Mathf.Abs(Mathf.Sin(now * 3.4f + p)), 1);
                s.pole.Tick(FlagPole.Flying + now % (2 * FlagPole.Loop));
            }
        }

        void Fight(int p, Scene s, float now, float k, float below, bool running)
        {
            var spot = Dry(p, new Vector2(.66f, below * .56f) * k, new Vector2(-.66f, below * .56f) * k);
            s.rebels.localPosition = spot;
            s.rebels.localScale = Vector3.one * (Fighters * k);
            int count = world.RebelsOf(p);
            if (s.count.text != count.ToString()) s.count.text = count.ToString();
            bool guarded = armies.PlaceOf(p, world.OwnerOf(p), out float unit) is { };
            var troops = armies.PlaceOf(p, world.OwnerOf(p), out unit) ?? Center(p);
            s.plate.localPosition = spot + new Vector2(.06f * k, -.3f * k - 1.8f * unit);
            s.plate.localScale = Vector3.one * unit;
            if (!running) return;
            var middle = Center(p) + spot;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = 0; i < Fires.Length; i++)
            {
                var at = middle + Fires[i] * (Fighters * k);
                effects.Burn(at, dt, 1.3f, 1.1f * k);
                // Black columns at both ends; the people in between stay in sight.
                if (i != 1 && Random.value < dt * 2.5f) effects.Smoke(at + new Vector2(0, .1f * k), 1, true, 70 * k, 14, 2.6f, .6f);
            }
            if (!guarded || now < s.nextShot) return;
            s.nextShot = now + Random.Range(.12f, .5f);
            Vector2 wall = middle + new Vector2(Random.Range(-.4f, .3f), .3f) * (k * .8f), guards = troops + new Vector2(Random.Range(-1.5f, 1.5f), Bottom) * unit;
            bool rebel = Random.value < .55f;
            var (from, to) = rebel ? (wall, guards) : (guards, wall);
            effects.Flash(from, 34 * k);
            effects.Tracer(from, to, true);
            if (Random.value < .3f) effects.Hit(to, .35f * k);
        }

        const float Bottom = MapArmies.Bottom + 5;
    }
}
