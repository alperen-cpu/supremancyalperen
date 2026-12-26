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
            public LiveFigure unit, second;
            public SpriteRenderer flag;
            /// <summary>Where it was last seen, where it is going, and the headings it is drawn with.</summary>
            public Vector2 seen;
            public float course = -.55f, heading = -.55f, aim = -.55f, foeward, shelled = -99;
            public bool met;
            public TextMeshPro count;
            public GameObject health;
            public MeshRenderer plate, rim;
            public Vector2 at, shift;
            public int size;
            public bool many;
            public Unit first, behind;
            public bool ship, ride;
            /// <summary>Its units fight on stage; only the plate is left.</summary>
            public bool staged;
            /// <summary>False when only the plate fits.</summary>
            public bool figure = true;
            /// <summary>Drawn as part of a neighbour's plate.</summary>
            public bool merged;
            /// <summary>Units of merged neighbours that its number includes.</summary>
            public int extra, shown = -1;
            public Vector2 nudge, wanted;
            /// <summary>1 while it is held.</summary>
            public float lift;
            /// <summary>The general who leads it, made when first needed.</summary>
            public MapFace face;
        }

        // Sizes are in label units, like MapLabels; the root scale turns them into map units.
        public const float Size = 8f, Bottom = 1.2f, Height = 9.6f;
        const int ManyFrom = 10;
        const float MaxScale = .2f, FlagSize = 3.1f, BarWidth = 6.9f, BarHeight = .7f, PlateWidth = 8f, PlateHeight = 3f;
        const float StandingSeconds = .2f, PathSeconds = .05f, TidySeconds = .2f, OthersFrom = 16f;
        /// <summary>Radius of a general's picture, where it is beside the plate, and how much room it takes there.</summary>
        const float FaceRadius = 2.5f, FaceX = -6.2f, FaceY = .8f, FaceRoom = 5.2f, FaceHigh = 6.4f;
        const int Order = MapDraw.OrderText + 4, OrderPath = MapDraw.OrderSelect + 1;

        readonly MapData data;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly Transform parent;
        readonly BattleSmoke smoke;
        /// <summary>Battles seen from close up.</summary>
        public readonly BattleStages Stages;
        public readonly SeaStages Sea;
        public readonly AirRaids Raids;
        readonly Dictionary<Army, Piece> pieces = new();
        readonly List<Army> lost = new();
        readonly Material barBack, barFill, barLow, ringMaterial;
        readonly Material[] plates = new Material[4], rims = new Material[4];
        readonly Mesh quad, plateMesh, rimMesh;
        readonly Transform ring, target, mark;
        readonly Material starGold, starDark;
        readonly Moods moods;
        readonly TextMeshPro arrival;
        readonly MeshFilter[] roads = new MeshFilter[3];
        readonly bool[] standing;
        World world;
        /// <summary>Whether the clock of the match runs; the guns rest while it does not.</summary>
        bool running;
        double clock;
        float moved;
        float nextStanding, nextPath, nextTidy, tidyZoom, lastScale = .1f;
        readonly List<(Army army, Piece piece)> crowd = new();
        readonly List<(Rect box, Piece piece, int owner)> taken = new();
        static readonly Vector2[] Nudges = { Vector2.zero, Vector2.up, Vector2.down, Vector2.right, Vector2.left, new(1, 1), new(-1, 1), new(1, -1), new(-1, -1) };

        /// <summary>The parts of the map armies cover; new whenever they made room for each other.</summary>
        public readonly List<Rect> Covered = new();
        public event Action Tidied;
        /// <summary>An army appeared in or left this province.</summary>
        public event Action<int> StandingChanged;
        public Army Selected { get; set; }
        public int Viewer { get; set; }
        /// <summary>Whether armies stand below the name of this province because its town is above it.</summary>
        public Func<int, bool> Aside = _ => false;
        /// <summary>How much lower the name stands, in map units.</summary>
        public Func<int, float> Drop = _ => 0;
        /// <summary>That far below, in label units.</summary>
        public const float AsideBy = 18;

        public MapArmies(MapData data, MapDraw draw, GameArt art, Transform parent, Night night, Func<Vector2, bool> land, Moods moods)
        {
            this.moods = moods;
            starGold = draw.Fill(GeneralText.Gold, 0, 0);
            starDark = draw.Fill(new Color(.08f, .094f, .1f), 0, 0);
            this.data = data;
            this.draw = draw;
            this.art = art;
            this.parent = parent;
            standing = new bool[data.provinces.Length];
            smoke = new BattleSmoke(parent, art, Order);
            Stages = new BattleStages(parent, art, night, Order - 2, Center);
            Raids = new AirRaids(parent, art, Stages, night) { Land = land, Center = Center, Spot = Spot, Tint = c => Sides.Of(world, Viewer, c).Bright() };
            Sea = new SeaStages(art, Stages, night) { Land = land, Point = Point, BombsOn = Raids.ImpactIn };
            Stages.BombsOn = Raids.ImpactIn;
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
            mark = draw.Add("General kime", Hoop(1, .925f), draw.Fill(new Color(1f, .88f, .54f), 0, 0), Order + 8, parent).transform;
            target = draw.Add("Hedef", disc, draw.Fill(new Color(1f, .9f, .55f), 0, 0), OrderPath + 1, parent).transform;
            arrival = MapLabels.Text("", target, 30, new Color(1f, .93f, .66f));
            arrival.fontStyle = FontStyles.Bold;
            arrival.sortingOrder = Order + 7;
            arrival.rectTransform.localPosition = new Vector3(0, -9.5f);
            roads[0] = draw.Add("Yollar", null, draw.Route(new Color(.62f, .60f, .50f), new Color(.96f, .93f, .80f), 9, .6f, .5f), OrderPath, parent);
            roads[1] = draw.Add("Seçili yol", null, draw.Route(new Color(.80f, .56f, .10f), new Color(1f, .93f, .62f), 17, .95f, .9f), OrderPath, parent);
            roads[2] = draw.Add("Saldırı yolu", null, draw.Route(new Color(.72f, .10f, .06f), new Color(1f, .72f, .55f), 17, .95f, 1.1f), OrderPath, parent);
        }

        public void Bind(World match)
        {
            world = match;
            Raids.Bind(match);
            Sea.Bind(match);
            match.Shelled += (guns, at) =>
            {
                if (!pieces.TryGetValue(guns, out var p)) return;
                p.shelled = Time.unscaledTime;
                p.foeward = LiveUnits.Heading(Point(at) - Point(guns));
            };
        }

        /// <summary>Where the units of an army are to be seen right now.</summary>
        Vector2 Spot(Army a, Unit kind) => Stages.SpotOf(a, kind) ?? Sea.SpotOf(a) ?? Standing(a) + new Vector2(0, UnitY * .6f * lastScale);

        /// <summary>Where its piece is drawn.</summary>
        public Vector2 Standing(Army a) => pieces.TryGetValue(a, out var p) && !a.OnRoad ? p.at : Point(a);

        /// <summary>Corners of one leg that still lie ahead, its end included.</summary>
        IEnumerable<Vector2> LegOf(int from, int to, double done)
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
                    if (passed > done * lane.length + 1) yield return Corner(at);
                }
            }
            yield return Center(to);
        }

        /// <summary>Adds the places an army would pass on this route.</summary>
        public void AddWay(List<Vector2> way, Army a, IReadOnlyList<int> route)
        {
            int last = a.From;
            for (int i = 0; i < route.Count; i++)
            {
                bool back = i == 0 && a.OnRoad && route[0] == a.From;
                way.AddRange(back ? LegOf(a.To, a.From, 1 - world.ProgressOf(a)) : LegOf(last, route[i], i == 0 ? world.ProgressOf(a) : 0));
                last = route[i];
            }
        }

        /// <summary>The middle of its plate, or of its units on a stage.</summary>
        public Vector2 HandleOf(Army a) => pieces.TryGetValue(a, out var p) && p.root.gameObject.activeSelf ? p.at + new Vector2(0, (p.figure ? Bottom + Height * .4f : PlateY) * lastScale) : Stages.SpotOf(a, a.CountOf(Unit.Tank) > 0 ? Unit.Tank : Unit.Infantry) ?? Standing(a);

        /// <summary>The army in the player's hand; it is lifted a little.</summary>
        public Army Held { get; set; }
        /// <summary>The army a general is held over.</summary>
        public Army Marked { get; set; }

        public void Pop(Army a)
        {
            if (pieces.TryGetValue(a, out var p)) p.lift = 2;
        }

        /// <summary>The army of this kind closest to the point, not far from it.</summary>
        public Army Near(Vector2 point, Func<Army, bool> such)
        {
            Army best = null;
            float nearest = 8 * lastScale;
            foreach (var a in world.Armies)
            {
                float d = Vector2.Distance(HandleOf(a), point);
                if (d >= nearest || !such(a)) continue;
                nearest = d;
                best = a;
            }
            return best;
        }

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
                if (!p.root.gameObject.activeSelf || p.merged) continue;
                float scale = p.root.localScale.x;
                var d = (point - (Vector2)p.root.localPosition) / scale - new Vector2(0, p.figure ? Bottom + Height / 2 : PlateY);
                if (d.x > Size * .5f || d.x < -Size * .5f - (pair.Key.General != null ? FaceRoom : 0) || Mathf.Abs(d.y) > (p.figure ? Height * .55f : PlateHeight * .8f) || d.sqrMagnitude >= nearest) continue;
                nearest = d.sqrMagnitude;
                best = pair.Key;
            }
            return best ?? Stages.At(point, Viewer) ?? Sea.At(point);
        }

        public void Tick(float zoom, Vector2 eye)
        {
            if (world == null) return;
            if (world.Time != clock) moved = Time.unscaledTime;
            clock = world.Time;
            running = Time.unscaledTime - moved < .3f;
            Stages.Tick(world, Seen, zoom, eye, Point);
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            Sea.Tick(a => world.Sees(Viewer, a), zoom, eye, dt);
            Raids.Tick(dt);
            if (Time.unscaledTime >= nextStanding)
            {
                nextStanding = Time.unscaledTime + StandingSeconds;
                UpdateStanding();
            }
            if (Selected != null && !Selected.Alive) Selected = null;

            // What bombs have destroyed stands until they are seen to hit.
            foreach (var pair in pieces) if (!pair.Key.Alive && (pair.Value.staged || Raids.ImpactIn(pair.Key) <= 0)) lost.Add(pair.Key);
            foreach (var a in lost)
            {
                pieces[a].face?.Dispose();
                Object.Destroy(pieces[a].root.gameObject);
                pieces.Remove(a);
            }
            lost.Clear();

            float scale = Mathf.Min(zoom * MapLabels.MarkerScale, MaxScale);
            lastScale = scale;
            foreach (var a in world.Forces)
            {
                bool show = world.Sees(Viewer, a) && (a.Owner == Viewer || zoom < OthersFrom) && !Stages.Holds(a);
                if (!pieces.TryGetValue(a, out var piece))
                {
                    if (!show) continue;
                    pieces[a] = piece = Make(a);
                }
                if (!show) piece.merged = false;
                if (piece.root.gameObject.activeSelf != (show && !piece.merged)) piece.root.gameObject.SetActive(show && !piece.merged);
                if (!show) continue;
                Place(a, piece, scale);
                crowd.Add((a, piece));
            }
            if (Time.unscaledTime >= nextTidy || Mathf.Abs(zoom / tidyZoom - 1) > .03f)
            {
                nextTidy = Time.unscaledTime + TidySeconds;
                tidyZoom = zoom;
                Tidy(scale);
            }
            crowd.Clear();

            var ringed = Held ?? Selected;
            bool selected = ringed != null && pieces.TryGetValue(ringed, out var s) && s.root.gameObject.activeSelf;
            if (ring.gameObject.activeSelf != selected) ring.gameObject.SetActive(selected);
            if (selected)
            {
                ring.localPosition = pieces[ringed].at + new Vector2(0, Bottom * scale);
                ring.localScale = new Vector3(Size * .95f, Size * .36f, 1) * scale;
                var c = ringMaterial.color;
                c.a = .5f + .2f * Mathf.Sin(Time.unscaledTime * 5);
                ringMaterial.color = c;
            }

            bool marked = Marked != null && pieces.TryGetValue(Marked, out var m) && m.root.gameObject.activeSelf;
            if (mark.gameObject.activeSelf != marked) mark.gameObject.SetActive(marked);
            if (marked)
            {
                mark.localPosition = HandleOf(Marked) - new Vector2(0, 2 * scale);
                mark.localScale = new Vector3(7.8f + .4f * Mathf.Sin(Time.unscaledTime * 8), 4.4f, 1) * scale;
            }

            if (Time.unscaledTime >= nextPath)
            {
                nextPath = Time.unscaledTime + PathSeconds;
                DrawRoads();
            }
            bool going = Selected != null && Selected.Owner == Viewer && (Selected.OnRoad || Selected.UnderWay);
            if (target.gameObject.activeSelf != going) target.gameObject.SetActive(going);
            if (going)
            {
                var way = Selected.IsFleet ? world.CourseLeft(Selected) : null;
                target.localPosition = way != null ? new Vector2((float)way[^2], (float)way[^1]) / 100 : Center(Selected.Target);
                target.localScale = Vector3.one * (scale * .95f);
                arrival.text = GameText.Duration(world.TimeLeft(Selected));
            }
            smoke.Tick(world, BattlePoint, b => Seen(b) && !Stages.Shows(b), scale);
        }

        /// <summary>
        /// Makes room: the most important armies keep their picture, others in the way shrink to their plate and move
        /// aside, and a plate that still finds no room is counted in with a neighbour of the same country.
        /// </summary>
        void Tidy(float scale)
        {
            // Plates of units on stage stay where they are, so the others have to see to it.
            int Weight(Army a) => (pieces[a].staged ? 2000000 : 0) + (a == Selected ? 1000000 : 0) + (a.Battle != null ? 100000 : 0) + (a.Owner == Viewer ? 10000 : 0) + (a.General != null ? 3000 : 0) + a.Size;
            crowd.Sort((x, y) => Weight(x.army) != Weight(y.army) ? Weight(y.army).CompareTo(Weight(x.army)) : x.army.Id.CompareTo(y.army.Id));
            taken.Clear();
            var plate = new Vector2(PlateWidth + .7f, PlateHeight + .7f);
            var full = new Vector2(Size * .98f, Height);
            foreach (var (_, p) in crowd) p.extra = 0;
            foreach (var (a, p) in crowd)
            {
                // A general stands to the left of the plate.
                float room = a.General != null ? FaceRoom : 0;
                var own = room > 0 ? new Vector2(plate.x, FaceHigh) : plate;
                Rect At(Vector2 size, float middle, Vector2 aside) => new(p.at - p.nudge * scale + (aside + new Vector2(-room, middle) - size / 2) * scale, (size + new Vector2(room, 0)) * scale);
                p.merged = false;
                p.wanted = Vector2.zero;
                if (p.staged)
                {
                    p.figure = false;
                    taken.Add((At(own, PlateY, Vector2.zero), p, a.Owner));
                    continue;
                }
                var box = At(full, Bottom + Height / 2, Vector2.zero);
                p.figure = a == Selected || Free(box);
                if (!p.figure)
                {
                    bool found = false;
                    // Beside plates first; past a general it takes a larger step.
                    foreach (var step in new[] { plate, new Vector2(plate.x + FaceRoom, (FaceHigh + own.y) / 2) })
                    {
                        foreach (var way in Nudges)
                        {
                            box = At(own, PlateY, Vector2.Scale(way, step));
                            if (!(found = Free(box))) continue;
                            p.wanted = Vector2.Scale(way, step);
                            break;
                        }
                        if (found) break;
                    }
                    if (!found)
                    {
                        box = At(own, PlateY, Vector2.zero);
                        var host = Host(box, a.Owner);
                        if (host != null)
                        {
                            p.merged = true;
                            host.extra += a.Size;
                            continue;
                        }
                    }
                }
                taken.Add((box, p, a.Owner));
            }
            Covered.Clear();
            foreach (var t in taken) Covered.Add(t.box);
            Tidied?.Invoke();
        }

        bool Free(Rect box)
        {
            foreach (var other in taken) if (other.box.Overlaps(box)) return false;
            return true;
        }

        Piece Host(Rect box, int owner)
        {
            // Look a little further than the plate itself: the ones beside it were nudged there.
            var near = new Rect(box.min - box.size, box.size * 3);
            Piece best = null;
            float least = float.MaxValue;
            foreach (var other in taken)
            {
                if (other.owner != owner || !other.box.Overlaps(near)) continue;
                float far = (other.box.center - box.center).sqrMagnitude;
                if (far >= least) continue;
                least = far;
                best = other.piece;
            }
            return best;
        }

        /// <summary>An air strike hits here.</summary>
        public void Burst(Vector2 at, float size = 1) => smoke.Burst(at, lastScale * size);

        /// <summary>Where an attacker of this battle can be seen firing from.</summary>
        public Vector2? AttackerSpot(Battle b)
        {
            foreach (var a in b.Armies) if (world.IsAttacking(a) && Stages.SpotOf(a, Unit.Tank) is { } at) return at;
            return null;
        }

        public bool Seen(Battle b)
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
            var low = new Vector2(0, Bottom + PlateHeight / 2);
            var p = new Piece { root = root };
            p.unit = new LiveFigure(art, root, Order);
            p.second = new LiveFigure(art, root, Order - 1);
            p.flag = art.Place(art.Flag(a.Owner), root, low + new Vector2(-PlateWidth * .27f, .15f), FlagSize, Order + 3);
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
            p.count.rectTransform.localPosition = low + new Vector2(PlateWidth * .22f, .15f);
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
            p.nudge = Vector2.Lerp(p.nudge, p.wanted, 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime));
            var spot = Point(a) + p.shift * (Size * scale) + p.nudge * scale;
            bool staged = Stages.PlateOf(a, out var plateAt, out int before) || Sea.PlateOf(a, out plateAt);
            if (staged) spot = plateAt + new Vector2(before * (PlateWidth + 1), -PlateY) * scale;
            if (p.staged != staged)
            {
                p.staged = staged;
                nextTidy = 0;
                if (staged) p.figure = false;
            }
            p.at = spot;
            p.root.localPosition = p.at;
            p.lift = Mathf.MoveTowards(p.lift, a == Held ? 1 : 0, Time.unscaledDeltaTime * 7);
            p.root.localScale = Vector3.one * (scale * (1 + .13f * p.lift));
            var side = Sides.Of(world, Viewer, a.Owner);
            p.plate.sharedMaterial = plates[(int)side];
            p.rim.sharedMaterial = rims[(int)side];
            if (a.General != null)
            {
                p.face ??= new MapFace(art, draw, starGold, starDark, p.root, new Vector2(FaceX, PlateY + FaceY), FaceRadius, Order + 5);
                p.face.Show(a.General, moods.Of(a.General), side.Bright());
            }
            else p.face?.Hide();
            int size = a.Size;
            bool ship = world.AtSea(a) && world.BoardingLeft(a) <= 0;
            bool back = a.OnRoad && Center(a.To).x < Center(a.From).x;
            if (a.IsFleet)
            {
                var way = a.UnderWay ? world.CourseLeft(a) : null;
                back = way == null || way.Count < 4 || way[2] == way[0] ? p.unit.Left : way[2] < way[0];
            }
            var (first, behind) = Faces(a);
            // On the road infantry rides and trucks tow the guns, but not in a fight or on a ship.
            bool ride = a.OnRoad && a.Battle == null && !world.AtSea(a);
            int shown = size + p.extra;
            if (p.shown != shown || p.size != size)
            {
                p.shown = shown;
                p.count.text = p.extra > 0 ? shown + "+" : shown.ToString();
                p.count.fontSize = p.count.text.Length < 3 ? 32 : p.count.text.Length == 3 ? 26 : 21;
            }
            if (p.size != size || p.ship != ship || p.ride != ride || p.first != first || p.behind != behind)
            {
                p.ride = ride;
                p.first = first;
                p.behind = behind;
                p.size = size;
                p.ship = ship;
                Sprite Face(Unit u) => ride && u == Unit.Infantry ? art.Of(Icon.Truck) : ride && u == Unit.Artillery ? art.Of(Icon.Towed) : art.Of(u);
                // Truck and gun share one picture, so it is drawn larger.
                float Long(Unit u) => ride && !ship && u == Unit.Artillery ? 1.3f : 1;
                LiveFigure.Look Look(Unit u) => ship || ride && u is Unit.Infantry or Unit.Artillery ? LiveFigure.Look.Icon : u switch
                {
                    Unit.Tank => LiveFigure.Look.Tank, Unit.Infantry => LiveFigure.Look.Squad, Unit.Artillery => LiveFigure.Look.Gun, Unit.Warship => LiveFigure.Look.Ship, _ => LiveFigure.Look.Icon
                };
                // A big army shows a second squad, tank or ship behind the first; guns and air defence always show.
                bool many = size > (a.IsFleet ? 1 : ManyFrom) || !ship && behind != first;
                float width = ship || a.IsFleet ? Size * 1.4f : first == Unit.Infantry && !ride ? Size * 1.02f : Size * 1.15f, y = first != Unit.Infantry || ship || ride ? UnitY - Size * .12f : UnitY;
                p.second.Wear(Look(behind), ship ? art.Of(Icon.Ship) : Face(behind), new Vector2(Size * .24f, y + Size * .2f), width * .86f * Long(behind));
                p.unit.Wear(Look(first), ship ? art.Of(Icon.Ship) : Face(first), new Vector2(many ? -Size * .12f : 0, y), width * Long(first));
                p.many = many;
            }
            p.unit.Left = p.second.Left = back;
            p.unit.Enabled = p.figure;
            p.second.Enabled = p.figure && p.many;
            if (p.figure) Steer(a, p);
            float health = (float)world.HealthOf(a);
            bool hurt = health < .995f || a.Battle != null;
            if (p.health.activeSelf != hurt) p.health.SetActive(hurt);
            if (!hurt) return;
            p.bar.localPosition = new Vector3(.15f, 0);
            p.bar.localScale = new Vector3((BarWidth - .3f) * health, BarHeight - .3f, 1);
            p.bar.GetComponent<MeshRenderer>().sharedMaterial = health < .4f ? barLow : barFill;
        }

        /// <summary>Units look where they go, and at the enemy while they fight.</summary>
        void Steer(Army a, Piece p)
        {
            var here = Point(a);
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            bool first = !p.met;
            if (first)
            {
                p.met = true;
                p.seen = here;
                if (a.OnRoad) p.course = LiveUnits.Heading(Center(a.To) - here);
            }
            else if ((here - p.seen).sqrMagnitude > 1e-6f)
            {
                p.course = LiveUnits.Heading(here - p.seen);
                p.seen = here;
            }
            bool shells = now - p.shelled < 4.3f;
            float aim = p.course, fight = -1;
            if (a.Battle != null)
            {
                var way = BattlePoint(a.Battle) - p.at;
                if (way.sqrMagnitude > 1e-4f) p.course = aim = LiveUnits.Heading(way);
                if (running) fight = now + a.Id * .7f;
            }
            else if (shells)
            {
                aim = p.foeward;
                fight = now - p.shelled;
            }
            p.heading = first ? p.course : LiveUnits.Turn(p.heading, p.course, dt * 3);
            p.aim = first ? aim : LiveUnits.Turn(p.aim, aim, dt * 3.4f);
            p.unit.Show(p.heading, p.aim, fight);
            p.second.Show(p.heading, p.aim, fight < 0 ? fight : fight + (shells ? 0 : 1.1f));
        }

        /// <summary>The unit drawn in front and the one behind it.</summary>
        static (Unit, Unit) Faces(Army a)
        {
            if (a.IsFleet) return (Unit.Warship, Unit.Warship);
            bool guns = a.CountOf(Unit.Artillery) > 0, flak = a.CountOf(Unit.AirDefence) > 0;
            var first = a.CountOf(Unit.Tank) > 0 ? Unit.Tank : a.CountOf(Unit.Infantry) > 0 ? Unit.Infantry : guns ? Unit.Artillery : Unit.AirDefence;
            return (first, guns ? Unit.Artillery : flak ? Unit.AirDefence : first);
        }

        const float PlateY = Bottom + PlateHeight / 2;
        const float UnitY = Bottom + PlateHeight * .62f + Size / 2;

        /// <summary>A flat ring.</summary>
        static Mesh Hoop(float outer, float inner)
        {
            const int n = 48;
            var verts = new Vector3[2 * n];
            var tris = new int[6 * n];
            for (int i = 0; i < n; i++)
            {
                var way = new Vector3(Mathf.Cos(2 * Mathf.PI * i / n), Mathf.Sin(2 * Mathf.PI * i / n));
                (verts[2 * i], verts[2 * i + 1]) = (way * outer, way * inner);
                int a = 2 * i, b = 2 * ((i + 1) % n);
                new[] { a, a + 1, b, b, a + 1, b + 1 }.CopyTo(tris, 6 * i);
            }
            return new Mesh { name = "Halka", vertices = verts, triangles = tris };
        }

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
            if (a.IsFleet) return Vector2.zero;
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
            return basis + new Vector2(before * 1.02f, !a.OnRoad && Aside(a.From) ? -(AsideBy + Drop(a.From) / lastScale) / Size : 0);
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
                void Leg(int from, int to, double done)
                {
                    foreach (var p in LegOf(from, to, done)) Add(p);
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
            foreach (var f in world.Fleets)
                if (f.Owner == Viewer && f.UnderWay) strips[f == Selected ? 1 : 0].Add(FromTarget(world.CourseLeft(f).ConvertAll(v => (float)v / 100)), -1, 1, false);
            for (int i = 0; i < roads.Length; i++)
            {
                if (roads[i].sharedMesh) Object.Destroy(roads[i].sharedMesh);
                roads[i].sharedMesh = strips[i].IsEmpty ? null : strips[i].Build("Yol");
            }
        }
    }
}
