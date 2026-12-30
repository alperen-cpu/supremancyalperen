using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>Planes on their way to a target and back, the hits they score, and the range of the chosen base.</summary>
    public class MapFlights
    {
        class Piece
        {
            public Transform root;
            // The leader and up to two wingmen.
            public Transform[] planes;
            public SpriteRenderer[] shadows, trails;
            public TextMeshPro count;
            public float angle;
            /// <summary>Was on the runway in the last picture.</summary>
            public bool rolled;
            /// <summary>Drawn by <see cref="Raids"/> now.</summary>
            public bool live;
            public Vector2 at, goal, seen;
        }

        /// <summary>A mark on the radar that lights up when the beam passes.</summary>
        class Blip
        {
            public Transform root;
            public Material material;
        }

        const float RadarTurns = .22f, WaySeconds = .05f;
        const float Size = 7.6f, MaxScale = .2f, MarkRadius = .42f, Kilometre = 1 / 100f;
        const int Order = MapDraw.OrderText + 16;

        readonly GameArt art;
        readonly Transform parent;
        readonly Dictionary<Flight, Piece> pieces = new();
        readonly List<Flight> gone = new();
        readonly GameObject range;
        readonly Material radar;
        readonly List<Blip> bases = new(), targets = new();
        readonly MeshFilter[] ways = new MeshFilter[2];
        readonly Mesh bracket, ring;
        readonly MapDraw draw;
        readonly TMPro.TextMeshPro[] rings = new TMPro.TextMeshPro[4];
        /// <summary>Kilometres the radar shows now.</summary>
        double reach;
        readonly Sprite trail;
        float opened, nextWays;
        int rangeOf = -1;
        World world;

        public int Viewer { get; set; }
        /// <summary>Draws flights that are seen from close up.</summary>
        public AirRaids Raids { get; set; }
        /// <summary>The end of the runway of a base that is seen from close up.</summary>
        public System.Func<int, Vector2?> Runway = _ => null;
        /// <summary>Still rolling on the runway.</summary>
        public System.Func<Flight, bool> Rolling = _ => false;

        public MapFlights(MapDraw draw, GameArt art, Transform parent)
        {
            this.art = art;
            this.draw = draw;
            this.parent = parent;
            radar = draw.Radar(1);
            var square = new Mesh { name = "Radar", vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, bounds = new Bounds(Vector3.zero, Vector3.one * (float)Balance.LongAirRange * Kilometre * 3) };
            range = draw.Add("Radar", square, radar, MapDraw.OrderSelect, parent).gameObject;
            for (int k = 1; k <= 4; k++)
            {
                var km = MapLabels.Text("", range.transform, 2.6f, new Color(.62f, 1f, .74f, .9f));
                km.sortingOrder = MapDraw.OrderSelect + 2;
                rings[k - 1] = km;
            }
            ring = Circle(MarkRadius);
            bracket = Brackets(MarkRadius * 1.1f);
            trail = Trail();
            ways[0] = draw.Add("Uçuş yolu", null, draw.Route(new Color(.25f, .52f, .62f), new Color(.82f, .97f, 1f), 7, .75f, 1.6f), MapDraw.OrderSelect + 1, parent);
            ways[1] = draw.Add("Düşman uçuşu", null, draw.Route(new Color(.72f, .10f, .06f), new Color(1f, .72f, .55f), 7, .85f, 1.6f), MapDraw.OrderSelect + 1, parent);
            range.SetActive(false);
        }

        public void Bind(World match) => world = match;

        internal static Mesh Circle(float radius)
        {
            var circle = new float[2 * 96];
            for (int i = 0; i < 96; i++)
            {
                float t = i * Mathf.PI / 48;
                circle[2 * i] = Mathf.Cos(t) * radius;
                circle[2 * i + 1] = Mathf.Sin(t) * radius;
            }
            var strip = new StripBuilder();
            strip.Add(circle, -1, 1, true);
            return strip.Build("Çember");
        }

        /// <summary>Four corners around a target.</summary>
        static Mesh Brackets(float r)
        {
            var strip = new StripBuilder();
            float leg = r * .55f;
            foreach (var (x, y) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) })
                strip.Add(new[] { x * (r - leg), y * r, x * r, y * r, x * r, y * (r - leg) }, -1, 1, false);
            return strip.Build("Hedef köşeleri");
        }

        /// <summary>Two exhaust streaks, hot at the right end.</summary>
        static Sprite Trail()
        {
            const int w = 128, h = 32;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Uçak izi", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float along = (x + .5f) / w, v = (y + .5f) / h, spread = Mathf.Lerp(.11f, .045f, along);
                    float a = Mathf.Exp(-Mathf.Pow((v - .4f) / spread, 2)) + Mathf.Exp(-Mathf.Pow((v - .6f) / spread, 2));
                    float hot = Mathf.InverseLerp(.86f, 1, along);
                    var c = Color.Lerp(new Color(.93f, .95f, .98f), new Color(1f, .62f, .22f), hot);
                    c.a = Mathf.Clamp01(a) * Mathf.Pow(along, 1.6f) * Mathf.Lerp(.55f, 1, hot);
                    texture.SetPixel(x, y, c);
                }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(1, .5f), w, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Opens the radar of this base; -1 closes it.</summary>
        public void ShowRange(int province)
        {
            if (province != rangeOf) opened = Time.unscaledTime;
            rangeOf = province;
        }

        /// <summary>Research lets planes fly farther.</summary>
        void SetReach(double km)
        {
            if (km == reach) return;
            reach = km;
            float radius = (float)km * Kilometre;
            radar.SetFloat("_Radius", radius);
            for (int k = 1; k <= 4; k++)
            {
                rings[k - 1].text = $"{km * k / 4:0} km";
                rings[k - 1].rectTransform.localPosition = new Vector3(0, radius * k / 4 - .16f);
            }
        }

        void DrawRange(System.Func<int, Vector2> center)
        {
            range.SetActive(rangeOf >= 0);
            int friends = 0, enemies = 0;
            if (rangeOf >= 0)
            {
                SetReach(world.AirRangeOf(Viewer));
                float open = Mathf.SmoothStep(0, 1, (Time.unscaledTime - opened) / .45f), clock = Time.unscaledTime - opened;
                Vector2 middle = center(rangeOf);
                range.transform.localPosition = middle;
                radar.SetFloat("_Open", open);
                radar.SetFloat("_Clock", clock);
                void Mark(List<Blip> list, ref int used, Mesh mesh, Color color, Vector2 at)
                {
                    if (used == list.Count)
                    {
                        var material = draw.Line(color, .018f, 2.4f);
                        list.Add(new Blip { material = material, root = draw.Add("Radar izi", mesh, material, MapDraw.OrderSelect + 1, parent).transform });
                    }
                    var blip = list[used++];
                    var d = at - middle;
                    // The same turn as in MapRadar.shader: bright under the beam, then fading.
                    float behind = Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (2 * Mathf.PI) + clock * RadarTurns, 1);
                    float glow = Mathf.Exp(-behind * 4);
                    color.a = Mathf.Lerp(.5f, 1, glow) * open;
                    blip.material.color = Color.Lerp(color, new Color(1, 1, 1, color.a), glow * .45f);
                    blip.material.SetColor("_FadeColor", blip.material.color);
                    blip.root.localPosition = at;
                    blip.root.localScale = Vector3.one * (1 + .22f * glow);
                    blip.root.gameObject.SetActive(true);
                }
                for (int p = 0; p < world.ProvinceCount; p++)
                    if (p != rangeOf && world.OwnerOf(p) == Viewer && world.LevelOf(p, Building.Airbase) > 0 && world.AirDistance(rangeOf, p) <= reach)
                        Mark(bases, ref friends, ring, new Color(1f, .84f, .35f), center(p));
                foreach (var a in world.Forces)
                {
                    if (!world.AtWar(Viewer, a.Owner) || !world.Sees(Viewer, a)) continue;
                    var (x, y) = world.PointOf(a);
                    var at = MapTurn.In(new Vector2((float)x, (float)y) * Kilometre);
                    if ((at - middle).magnitude <= reach * Kilometre) Mark(targets, ref enemies, bracket, new Color(1f, .30f, .18f), at);
                }
            }
            for (int i = friends; i < bases.Count; i++) bases[i].root.gameObject.SetActive(false);
            for (int i = enemies; i < targets.Count; i++) targets[i].root.gameObject.SetActive(false);
        }

        /// <summary>The way each plane still has to go.</summary>
        void DrawWays(System.Func<int, Vector2> center)
        {
            if (Time.unscaledTime < nextWays) return;
            nextWays = Time.unscaledTime + WaySeconds;
            var strips = new[] { new StripBuilder(), new StripBuilder() };
            foreach (var pair in pieces)
            {
                var f = pair.Key;
                if (f.Phase != FlightPhase.Out) continue;
                Vector2 at = pair.Value.live ? pair.Value.seen : pair.Value.at, goal = pair.Value.goal;
                if ((goal - at).sqrMagnitude > .01f) strips[f.Owner == Viewer ? 0 : 1].Add(new[] { goal.x, goal.y, at.x, at.y }, -1, 1, false);
            }
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i].sharedMesh) Object.Destroy(ways[i].sharedMesh);
                ways[i].sharedMesh = strips[i].IsEmpty ? null : strips[i].Build("Uçuş yolu");
            }
        }

        /// <summary>The player's planes in the air under a finger, or null.</summary>
        /// <param name="reach">Map units a finger may be off.</param>
        public Flight At(Vector2 point, float reach, out float far)
        {
            Flight best = null;
            far = reach;
            foreach (var pair in pieces)
            {
                float d = Vector2.Distance(pair.Value.seen, point);
                if (pair.Key.Owner != Viewer || !pair.Key.Alive || d >= far) continue;
                (far, best) = (d, pair.Key);
            }
            return best;
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            foreach (var p in pieces.Values) (p.at, p.goal, p.seen, p.angle) = (spin.Of(p.at), spin.Of(p.goal), spin.Of(p.seen), p.angle + spin.Angle * Mathf.Rad2Deg);
            nextWays = 0;
        }

        /// <summary>Where the planes are drawn.</summary>
        public Vector2? PlaceOf(Flight f) => pieces.TryGetValue(f, out var p) ? p.seen : null;

        public bool Sees(Flight f) => world.Knows(Viewer, f.Owner) || f.Target?.Owner == Viewer || f.Works >= 0 && world.OwnerOf(f.Works) == Viewer;

        public void Tick(float zoom, Vector2 eye, System.Func<int, Vector2> center)
        {
            if (world == null) return;
            foreach (var km in rings) km.transform.localScale = Vector3.one * (zoom / 7.5f);
            DrawRange(center);
            foreach (var pair in pieces) if (!pair.Key.Alive || pair.Key.Phase == FlightPhase.Rearming) gone.Add(pair.Key);
            foreach (var f in gone)
            {
                Object.Destroy(pieces[f].root.gameObject);
                pieces.Remove(f);
            }
            gone.Clear();
            float scale = Mathf.Min(zoom * MapLabels.MarkerScale, MaxScale) * MapLabels.Grow;
            foreach (var f in world.Flights)
            {
                if (f.Phase == FlightPhase.Rearming || !Sees(f)) continue;
                bool fresh = !pieces.TryGetValue(f, out var p);
                if (fresh) pieces[f] = p = Make(f);
                var runway = Runway(f.Base);
                Vector2 home = runway ?? center(f.Base), goal = MapTurn.In(new Vector2((float)f.X, (float)f.Y) * Kilometre);
                if (f.Phase == FlightPhase.Out && f.Target is { Alive: true })
                {
                    var (x, y) = world.PointOf(f.Target);
                    goal = MapTurn.In(new Vector2((float)x, (float)y) * Kilometre);
                }
                float t = (float)world.ProgressOf(f);
                var (from, to) = f.Phase == FlightPhase.Out ? (home, goal) : (goal, home);
                float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
                p.angle = fresh ? angle : Mathf.LerpAngle(p.angle, angle, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime));
                p.root.localPosition = p.at = Vector2.Lerp(from, to, t);
                // Small on the ground, full size once it has climbed.
                float climbed = runway == null ? 1 : Mathf.Lerp(.5f, 1, Vector2.Distance(home, p.at) / .5f);
                p.root.localScale = Vector3.one * (scale * climbed);
                bool rolling = Rolling(f);
                // The close-up takes over where the runway ends.
                if (!rolling) Raids.Follow(f, p.at, from, to, t, zoom, eye, p.rolled);
                p.rolled = rolling;
                bool live = Raids.Shows(f, out var leader, out bool striking);
                // Low over the airfield, high in between.
                float height = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)) * 2.2f + .6f;
                p.goal = to;
                float flown = Vector2.Distance(from, to) * t / scale;
                var turn = Quaternion.Euler(0, 0, p.angle);
                for (int i = 0; i < p.planes.Length; i++)
                {
                    bool shown = i < f.Count && !live && !rolling;
                    p.planes[i].gameObject.SetActive(shown);
                    p.shadows[i].enabled = shown;
                    if (!shown) continue;
                    Vector3 place = turn * new Vector3(i == 0 ? 0 : -Size * .55f, i == 0 ? 0 : i == 1 ? Size * .5f : -Size * .5f);
                    p.planes[i].localPosition = place + new Vector3(0, height);
                    p.planes[i].localRotation = p.shadows[i].transform.localRotation = turn;
                    p.shadows[i].transform.localPosition = place + new Vector3(height * .5f, -height * .5f);
                    p.trails[i].transform.localScale = new Vector3(Mathf.Min(1.7f, flown / Size), 1.1f, 1);
                }
                p.count.rectTransform.localPosition = new Vector3(Size * .42f, height - Size * .38f);
                p.count.text = f.Count > 1 && !striking && !rolling ? f.Count.ToString() : "";
                // Where a finger has to tap.
                p.live = live;
                p.seen = live ? leader : p.at + new Vector2(0, height * scale);
                if (live) p.root.localPosition = leader - new Vector2(0, height) * scale;
            }
            DrawWays(center);
        }

        Piece Make(Flight f)
        {
            var root = new GameObject("Uçak").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = Order;
            var p = new Piece { root = root, planes = new Transform[3], shadows = new SpriteRenderer[3], trails = new SpriteRenderer[3] };
            for (int i = 0; i < 3; i++)
            {
                float size = i == 0 ? Size : Size * .82f;
                p.shadows[i] = art.Place(art.Of(Icon.Raid), root, Vector2.zero, size, 0);
                p.shadows[i].color = new Color(0, 0, 0, .35f);
                var sprite = art.Place(art.Of(Icon.Raid), root, Vector2.zero, size, 2);
                sprite.color = Color.Lerp(Sides.Of(world, Viewer, f.Owner).Bright(), Color.white, .72f);
                p.planes[i] = sprite.transform;
                p.trails[i] = art.Place(trail, p.planes[i], new Vector2(-.36f, 0), 1, 1);
            }
            p.count = MapLabels.Text("", root, 30, Color.Lerp(Sides.Of(world, Viewer, f.Owner).Bright(), Color.white, .4f));
            p.count.fontStyle = FontStyles.Bold;
            p.count.sortingOrder = 3;
            return p;
        }
    }
}
