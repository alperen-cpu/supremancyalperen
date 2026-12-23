using System;
using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>Armies as pieces standing on the map, the roads they follow, and the smoke of their battles.</summary>
    public class MapArmies
    {
        class Piece
        {
            public Transform root, bar;
            public SpriteRenderer unit, second, flag;
            public TextMeshPro count;
            public GameObject health;
            public MeshRenderer plate, rim;
            public Vector2 at, shift;
            public int size;
            public bool ship;
        }

        // Sizes are in label units, like MapLabels; the root scale turns them into map units.
        public const float Size = 8f, Bottom = 1.2f, Height = 9.6f;
        const float MaxScale = .2f, FlagSize = 3.1f, BarWidth = 6.9f, BarHeight = .7f, PlateWidth = 7.4f, PlateHeight = 3f;
        const float StandingSeconds = .2f, PathSeconds = .05f, OthersFrom = 16f;
        const int Order = MapDraw.OrderText + 4, OrderPath = MapDraw.OrderSelect + 1;

        readonly MapData data;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly Transform parent;
        readonly BattleSmoke smoke;
        readonly Dictionary<Army, Piece> pieces = new();
        readonly List<Army> lost = new();
        readonly Material barBack, barFill, barLow, ringMaterial;
        readonly Material[] plates = new Material[4], rims = new Material[4];
        readonly Mesh quad, plateMesh, rimMesh;
        readonly Transform ring, target;
        readonly TextMeshPro arrival;
        readonly MeshFilter[] roads = new MeshFilter[3];
        readonly bool[] standing;
        World world;
        float nextStanding, nextPath, lastScale = .1f;

        /// <summary>An army appeared in or left this province.</summary>
        public event Action<int> StandingChanged;
        public Army Selected { get; set; }
        public int Viewer { get; set; }

        public MapArmies(MapData data, MapDraw draw, GameArt art, Transform parent)
        {
            this.data = data;
            this.draw = draw;
            this.art = art;
            this.parent = parent;
            standing = new bool[data.provinces.Length];
            smoke = new BattleSmoke(parent, art, Order);
            barBack = draw.Fill(new Color(.05f, .06f, .07f), 0, 0);
            barFill = draw.Fill(new Color(.45f, .78f, .33f), 0, 0);
            barLow = draw.Fill(new Color(.92f, .36f, .2f), 0, 0);
            ringMaterial = draw.Fill(new Color(1f, .84f, .35f, .5f), 0, 0);
            quad = new Mesh { name = "Çubuk", vertices = new[] { new Vector3(0, -.5f), new Vector3(0, .5f), new Vector3(1, .5f), new Vector3(1, -.5f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            for (int i = 0; i < plates.Length; i++)
            {
                plates[i] = draw.Fill(((Side)i).Plate(), 0, 0);
                rims[i] = draw.Fill(((Side)i).Bright(), 0, 0);
            }
            plateMesh = Plate(PlateWidth, PlateHeight, .55f);
            rimMesh = Plate(PlateWidth + .6f, PlateHeight + .6f, .75f);
            var disc = MapMeshes.Marker("Halka", 20, .5f, 1);
            ring = draw.Add("Seçili ordu", disc, ringMaterial, Order - 1, parent).transform;
            target = draw.Add("Hedef", disc, draw.Fill(new Color(1f, .9f, .55f), 0, 0), OrderPath + 1, parent).transform;
            arrival = MapLabels.Text("", target, 30, new Color(1f, .93f, .66f));
            arrival.fontStyle = FontStyles.Bold;
            arrival.sortingOrder = Order + 7;
            arrival.rectTransform.localPosition = new Vector3(0, -9.5f);
            roads[0] = draw.Add("Yollar", null, draw.Route(new Color(.62f, .60f, .50f), new Color(.96f, .93f, .80f), 9, .6f, .5f), OrderPath, parent);
            roads[1] = draw.Add("Seçili yol", null, draw.Route(new Color(.80f, .56f, .10f), new Color(1f, .93f, .62f), 17, .95f, .9f), OrderPath, parent);
            roads[2] = draw.Add("Saldırı yolu", null, draw.Route(new Color(.72f, .10f, .06f), new Color(1f, .72f, .55f), 17, .95f, 1.1f), OrderPath, parent);
        }

        public void Bind(World match) => world = match;

        public bool StandsAt(int province) => standing[province];

        public void Refresh() => nextStanding = 0;

        /// <summary>The army piece under a point, or null.</summary>
        public Army At(Vector2 point)
        {
            Army best = null;
            float nearest = float.MaxValue;
            foreach (var pair in pieces)
            {
                var p = pair.Value;
                if (!p.root.gameObject.activeSelf) continue;
                float scale = p.root.localScale.x;
                var d = (point - (Vector2)p.root.localPosition) / scale - new Vector2(0, Bottom + Height / 2);
                if (Mathf.Abs(d.x) > Size * .5f || Mathf.Abs(d.y) > Height * .55f || d.sqrMagnitude >= nearest) continue;
                nearest = d.sqrMagnitude;
                best = pair.Key;
            }
            return best;
        }

        public void Tick(float zoom)
        {
            if (world == null) return;
            if (Time.unscaledTime >= nextStanding)
            {
                nextStanding = Time.unscaledTime + StandingSeconds;
                UpdateStanding();
            }
            if (Selected != null && !Selected.Alive) Selected = null;

            foreach (var a in pieces.Keys) if (!a.Alive) lost.Add(a);
            foreach (var a in lost)
            {
                Object.Destroy(pieces[a].root.gameObject);
                pieces.Remove(a);
            }
            lost.Clear();

            float scale = Mathf.Min(zoom * MapLabels.MarkerScale, MaxScale);
            lastScale = scale;
            foreach (var a in world.Armies)
            {
                bool show = world.Sees(Viewer, a) && (a.Owner == Viewer || zoom < OthersFrom);
                if (!pieces.TryGetValue(a, out var piece))
                {
                    if (!show) continue;
                    pieces[a] = piece = Make(a);
                }
                if (piece.root.gameObject.activeSelf != show) piece.root.gameObject.SetActive(show);
                if (show) Place(a, piece, scale);
            }

            bool selected = Selected != null && pieces.TryGetValue(Selected, out var s) && s.root.gameObject.activeSelf;
            if (ring.gameObject.activeSelf != selected) ring.gameObject.SetActive(selected);
            if (selected)
            {
                ring.localPosition = pieces[Selected].at + new Vector2(0, Bottom * scale);
                ring.localScale = new Vector3(Size * .95f, Size * .36f, 1) * scale;
                var c = ringMaterial.color;
                c.a = .5f + .2f * Mathf.Sin(Time.unscaledTime * 5);
                ringMaterial.color = c;
            }

            if (Time.unscaledTime >= nextPath)
            {
                nextPath = Time.unscaledTime + PathSeconds;
                DrawRoads();
            }
            bool going = Selected != null && Selected.Owner == Viewer && Selected.OnRoad;
            if (target.gameObject.activeSelf != going) target.gameObject.SetActive(going);
            if (going)
            {
                target.localPosition = Center(Selected.Target);
                target.localScale = Vector3.one * (scale * .95f);
                arrival.text = GameText.Duration(world.TimeLeft(Selected));
            }
            smoke.Tick(world, BattlePoint, Seen, scale);
        }

        /// <summary>An air strike hits here.</summary>
        public void Burst(Vector2 at) => smoke.Burst(at, lastScale);

        bool Seen(Battle b)
        {
            foreach (var a in b.Armies) if (world.Sees(Viewer, a)) return true;
            return false;
        }

        /// <summary>The middle of everyone fighting there.</summary>
        Vector2 BattlePoint(Battle b)
        {
            var sum = Vector2.zero;
            int count = 0;
            foreach (var a in b.Armies)
            {
                if (!pieces.TryGetValue(a, out var p)) continue;
                sum += p.at;
                count++;
            }
            return count > 0 ? sum / count : Center(b.Near);
        }

        void UpdateStanding()
        {
            var now = new bool[standing.Length];
            foreach (var a in world.Armies)
                if (!a.OnRoad && world.Sees(Viewer, a)) now[a.From] = true;
            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == standing[i]) continue;
                standing[i] = now[i];
                StandingChanged?.Invoke(i);
            }
        }

        Piece Make(Army a)
        {
            var root = new GameObject("Ordu " + a.Id).transform;
            root.SetParent(parent, false);
            // One army covers another as a whole; their numbers must not mix.
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = Order + a.Id % 6;
            var middle = new Vector2(0, UnitY);
            var low = new Vector2(0, Bottom + PlateHeight / 2);
            var p = new Piece { root = root };
            p.unit = art.Place(art.Of(Unit.Infantry), root, middle, Size, Order);
            p.second = art.Place(art.Of(Unit.Infantry), root, middle + new Vector2(Size * .2f, Size * .04f), Size, Order);
            p.flag = art.Place(art.Flag(a.Owner), root, low + new Vector2(-PlateWidth * .25f, .15f), FlagSize, Order + 3);
            p.rim = Slab(rimMesh, Order + 1);
            p.plate = Slab(plateMesh, Order + 2);
            MeshRenderer Slab(Mesh mesh, int order)
            {
                var piece = draw.Add("Plaka", mesh, rims[0], order, root);
                piece.transform.localPosition = low;
                return piece.GetComponent<MeshRenderer>();
            }
            p.count = MapLabels.Text("", root, 34, Color.white);
            p.count.fontStyle = FontStyles.Bold;
            p.count.rectTransform.localPosition = low + new Vector2(PlateWidth * .23f, .15f);
            p.count.sortingOrder = Order + 7;
            p.health = new GameObject("Can");
            p.health.transform.SetParent(root, false);
            p.health.transform.localPosition = new Vector3(-BarWidth / 2, Bottom + .05f);
            draw.Add("Arka", quad, barBack, Order + 3, p.health.transform).transform.localScale = new Vector3(BarWidth, BarHeight, 1);
            p.bar = draw.Add("Dolu", quad, barFill, Order + 4, p.health.transform).transform;
            p.shift = Shift(a);
            return p;
        }

        void Place(Army a, Piece p, float scale)
        {
            p.shift = Vector2.Lerp(p.shift, Shift(a), 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));
            p.at = Point(a) + p.shift * (Size * scale);
            p.root.localPosition = p.at;
            p.root.localScale = Vector3.one * scale;
            var side = Sides.Of(world, Viewer, a.Owner);
            p.plate.sharedMaterial = plates[(int)side];
            p.rim.sharedMaterial = rims[(int)side];
            int size = a.Size;
            bool ship = world.AtSea(a) && world.BoardingLeft(a) <= 0;
            if (ship) p.unit.flipX = Center(a.To).x < Center(a.From).x;
            if (p.size != size || p.ship != ship)
            {
                p.size = size;
                p.ship = ship;
                if (!ship) p.unit.flipX = false;
                p.count.text = size.ToString();
                bool tanks = a.CountOf(Unit.Tank) > 0;
                p.unit.sprite = ship ? art.Of(Icon.Ship) : art.Of(tanks ? Unit.Tank : Unit.Infantry);
                // Soldiers are thin, so more than one shows as a pair.
                p.unit.transform.localPosition = new Vector3(!ship && !tanks && size > 1 ? -Size * .1f : 0, tanks || ship ? UnitY - Size * .1f : UnitY);
                p.unit.transform.localScale = Vector3.one * (ship ? Size * 1.25f : tanks ? Size * 1.1f : Size);
                p.second.enabled = !ship && !tanks && size > 1;
            }
            float health = (float)world.HealthOf(a);
            bool hurt = health < .995f || a.Battle != null;
            if (p.health.activeSelf != hurt) p.health.SetActive(hurt);
            if (!hurt) return;
            p.bar.localPosition = new Vector3(.15f, 0);
            p.bar.localScale = new Vector3((BarWidth - .3f) * health, BarHeight - .3f, 1);
            p.bar.GetComponent<MeshRenderer>().sharedMaterial = health < .4f ? barLow : barFill;
        }

        const float UnitY = Bottom + PlateHeight * .62f + Size / 2;

        /// <summary>A slab with its corners cut off.</summary>
        static Mesh Plate(float width, float height, float cut)
        {
            float x = width / 2, y = height / 2;
            return new Mesh
            {
                name = "Plaka",
                vertices = new[] { new Vector3(-x, y - cut), new Vector3(-x + cut, y), new Vector3(x - cut, y), new Vector3(x, y - cut), new Vector3(x, cut - y), new Vector3(x - cut, -y), new Vector3(cut - x, -y), new Vector3(-x, cut - y) },
                triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7 }
            };
        }

        /// <summary>Where a piece stands beside its spot so that armies sharing it stay readable, in piece widths.</summary>
        Vector2 Shift(Army a)
        {
            if (a.Battle != null)
            {
                if (!a.OnRoad && !world.IsAttacking(a)) return Beside(a, Vector2.zero);
                var back = a.OnRoad ? Center(a.From) - Center(a.To) : Center(a.Origin) - Center(a.From);
                if (back.sqrMagnitude < 1e-6f) back = Vector2.left;
                return Beside(a, back.normalized * (a.OnRoad ? .55f : 1.05f));
            }
            return Beside(a, Vector2.zero);
        }

        Vector2 Beside(Army a, Vector2 basis)
        {
            int before = 0;
            bool attacking = world.IsAttacking(a);
            foreach (var b in world.Armies)
            {
                if (b == a) break;
                bool apart = a.OnRoad && a.Battle == null && System.Math.Abs(world.ProgressOf(a) - world.ProgressOf(b)) * world.Distance(a.From, a.To) > 60;
                if (!apart && b.OnRoad == a.OnRoad && b.From == a.From && b.To == a.To && b.Battle == a.Battle && (b.Battle == null || world.IsAttacking(b) == attacking)) before++;
            }
            return basis + new Vector2(before * .8f, 0);
        }

        Vector2 Center(int province) => new(data.provinces[province].x, data.provinces[province].y);
        public Vector2 Point(Army a)
        {
            var (x, y) = world.PointOf(a);
            return new Vector2((float)x, (float)y) / 100;
        }

        /// <summary>The way from its end to the army with rounded corners.</summary>
        static float[] FromTarget(List<float> points)
        {
            const float round = .3f;
            const int steps = 6;
            var way = new List<Vector2>();
            for (int i = points.Count - 2; i >= 0; i -= 2)
            {
                var p = new Vector2(points[i], points[i + 1]);
                if (way.Count == 0 || (way[^1] - p).sqrMagnitude > 1e-6f) way.Add(p);
            }
            var result = new List<float>();
            void Put(Vector2 p) { result.Add(p.x); result.Add(p.y); }
            for (int i = 0; i < way.Count; i++)
            {
                if (i == 0 || i == way.Count - 1)
                {
                    Put(way[i]);
                    continue;
                }
                Vector2 a = way[i - 1] - way[i], b = way[i + 1] - way[i];
                Vector2 from = way[i] + a.normalized * Mathf.Min(round, a.magnitude * .45f), to = way[i] + b.normalized * Mathf.Min(round, b.magnitude * .45f);
                for (int k = 0; k <= steps; k++)
                {
                    float t = (float)k / steps;
                    Put(Vector2.Lerp(Vector2.Lerp(from, way[i], t), Vector2.Lerp(way[i], to, t), t));
                }
            }
            return result.ToArray();
        }

        void DrawRoads()
        {
            var strips = new[] { new StripBuilder(), new StripBuilder(), new StripBuilder() };
            foreach (var a in world.Armies)
            {
                if (a.Owner != Viewer || !a.OnRoad) continue;
                var points = new List<float>();
                void Add(Vector2 p) { points.Add(p.x); points.Add(p.y); }
                // Corners of the way that still lie ahead.
                void Leg(int from, int to, double done)
                {
                    var lane = world.LaneOf(from, to);
                    if (lane != null)
                    {
                        bool forward = lane.a == from;
                        double passed = 0;
                        int n = lane.points.Length / 2;
                        Vector2 Corner(int k) => new Vector2((float)lane.points[2 * k], (float)lane.points[2 * k + 1]) / 100;
                        for (int k = 1; k < n - 1; k++)
                        {
                            int at = forward ? k : n - 1 - k;
                            passed += (Corner(at) - Corner(forward ? at - 1 : at + 1)).magnitude * 100;
                            if (passed > done * lane.length + 1) Add(Corner(at));
                        }
                    }
                    Add(Center(to));
                }
                Add(Point(a));
                if ((Point(a) - Center(a.To)).sqrMagnitude > 1e-6f) Leg(a.From, a.To, world.ProgressOf(a));
                int last = a.To;
                foreach (int p in a.Path)
                {
                    Leg(last, p, 0);
                    last = p;
                }
                strips[a != Selected ? 0 : world.AtWar(Viewer, world.OwnerOf(a.Target)) ? 2 : 1].Add(FromTarget(points), -1, 1, false);
            }
            for (int i = 0; i < roads.Length; i++)
            {
                if (roads[i].sharedMesh) Object.Destroy(roads[i].sharedMesh);
                roads[i].sharedMesh = strips[i].IsEmpty ? null : strips[i].Build("Yol");
            }
        }
    }
}
