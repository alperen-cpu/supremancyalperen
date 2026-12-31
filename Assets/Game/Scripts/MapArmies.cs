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
            /// <summary>The badge of its rank, made when first earned.</summary>
            public SpriteRenderer badge;
            public int rank;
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
            /// <summary>Its picture is drawn smaller to find room.</summary>
            public bool small, drawnSmall;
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
        /// <summary>How large a picture is that has little room, and how high it stands with its plate.</summary>
        const float SmallBy = .62f, SmallHeight = 5.6f;
        /// <summary>No army is drawn further than this from where it is, in map units of 100 km.</summary>
        const float Astray = .9f;
        /// <summary>The share of a plate that others may cover.</summary>
        const float Bearable = .28f;
        const int ManyFrom = 10;
        const float MaxScale = .2f, FlagSize = 3.1f, BarWidth = 6.9f, BarHeight = .7f, PlateWidth = 8f, PlateHeight = 3f;
        const float StandingSeconds = .2f, PathSeconds = .05f, TidySeconds = .2f, OthersFrom = 16f;
        /// <summary>Radius of a general's picture, where it is beside the plate, and how much room it takes there.</summary>
        const float FaceRadius = 2.5f, FaceX = -6.2f, FaceY = .8f, FaceRoom = 5.2f, FaceHigh = 6.4f;
        /// <summary>The badge of a rank to the left of the plate, or of the general.</summary>
        const float BadgeSize = 4.4f, BadgeRoom = 3f, BadgeHigh = 4.4f;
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
        readonly List<(Rect box, Rect top, Piece piece, int owner, bool fleet)> taken = new();
        readonly List<(Rect box, Rect top, Piece piece, int owner, bool fleet)> around = new();
        static readonly Vector2[] Nudges = { Vector2.zero, Vector2.up, Vector2.down, Vector2.right, Vector2.left, new(1, 1), new(-1, 1), new(1, -1), new(-1, -1) };

        // Of each: the plate, and what stands on it, which is narrower.
        static readonly Rect Nothing = new(float.MaxValue, float.MaxValue, 0, 0);

        /// <summary>The parts of the map armies cover; new whenever they made room for each other.</summary>
        public readonly List<Rect> Covered = new();
        public event Action Tidied;
        /// <summary>An army appeared in or left this province.</summary>
        public event Action<int> StandingChanged;
        public Army Selected { get; set; }
        public int Viewer { get; set; }
        /// <summary>Whether armies stand below the name of this province because its town is above it.</summary>
        public Func<int, bool> Aside = _ => false;
        /// <summary>The signs of the player's cities, which lie in front: no number may hide behind them.</summary>
        public IReadOnlyList<Rect> Signs = Array.Empty<Rect>();
        /// <summary>How much lower the name stands, in map units.</summary>
        public Func<int, float> Drop = _ => 0;
        /// <summary>A crowd stands in place of the army of this province.</summary>
        public Func<int, bool> Crowded = _ => false;
        /// <summary>The province at a place of the upright layer, or -1 at sea.</summary>
        public Func<Vector2, int> Under = _ => -1;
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
            Sea = new SeaStages(art, Stages, night) { Land = land, Point = Point, Goal = a => Center(a.To), BombsOn = Raids.ImpactIn };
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
            roads[0] = draw.Add("Yollar", null, draw.Route(new Color(.62f, .60f, .50f), new Color(.96f, .93f, .80f), 9, .6f, .5f), OrderPath);
            roads[1] = draw.Add("Seçili yol", null, draw.Route(new Color(.80f, .56f, .10f), new Color(1f, .93f, .62f), 17, .95f, .9f), OrderPath);
            roads[2] = draw.Add("Saldırı yolu", null, draw.Route(new Color(.72f, .10f, .06f), new Color(1f, .72f, .55f), 17, .95f, 1.1f), OrderPath);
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
            yield return Ground(to);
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
        public Vector2 HandleOf(Army a) => pieces.TryGetValue(a, out var p) && p.root.gameObject.activeSelf ? p.at + new Vector2(0, (p.figure ? Bottom + High(p) * .4f : PlateY) * lastScale) : Stages.SpotOf(a, a.CountOf(Unit.Tank) > 0 ? Unit.Tank : Unit.Infantry) ?? Standing(a);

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

        /// <summary>Where the army of a country stands in this province, or null; and the size of one label unit.</summary>
        public Vector2? PlaceOf(int province, int country, out float unit)
        {
            unit = lastScale;
            foreach (var pair in pieces)
                if (pair.Key.Owner == country && !pair.Key.IsFleet && !pair.Key.OnRoad && pair.Key.From == province && pair.Value.root.gameObject.activeSelf) return pair.Value.at;
            return null;
        }

        public float Below(int province) => Aside(province) ? (AsideBy + 2.2f) * lastScale + Drop(province) : 3.6f * lastScale;

        /// <summary>The room an army takes at least when it stands at this place.</summary>
        public static Rect Post(Vector2 at, float zoom)
        {
            float scale = ScaleAt(zoom);
            return new Rect(at + new Vector2(-(PlateWidth + .7f) / 2, Bottom - .05f) * scale, new Vector2(PlateWidth + .7f, SmallHeight) * scale);
        }

        static float ScaleAt(float zoom) => Mathf.Min(zoom * MapLabels.MarkerScale, MaxScale) * MapLabels.Grow;

        public bool StandsAt(int province) => standing[province];

        public void Refresh() => nextStanding = 0;

        /// <summary>The room it takes to the left of its plate.</summary>
        static float Left(Army a) => (a.General != null ? FaceRoom : 0) + (a.Rank > 0 ? BadgeRoom : 0);

        static float High(Piece p) => p.small ? SmallHeight : Height;

        /// <summary>The size of one label unit now, in map units.</summary>
        public float LabelUnit => lastScale;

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
                var d = (point - (Vector2)p.root.localPosition) / scale - new Vector2(0, p.figure ? Bottom + High(p) / 2 : PlateY);
                if (d.x > Size * .5f || d.x < -Size * .5f - Left(pair.Key) || Mathf.Abs(d.y) > (p.figure ? High(p) * .55f : PlateHeight * .8f) || d.sqrMagnitude >= nearest) continue;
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

            float scale = ScaleAt(zoom);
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
                target.localPosition = way != null ? MapTurn.In(new Vector2((float)way[^2], (float)way[^1]) / 100) : Center(Selected.Target);
                target.localScale = Vector3.one * (scale * .95f);
                arrival.text = GameText.Duration(world.TimeLeft(Selected));
            }
            smoke.Tick(world, BattlePoint, b => Seen(b) && !Stages.Shows(b), scale);
        }

        /// <summary>
        /// Makes room without taking anybody far from where they are. Everyone first finds a place for a small picture, or
        /// for the plate alone; what finds none is counted in with a neighbour of the same country. Then the most important
        /// ones grow to their full size where that covers nobody.
        /// </summary>
        void Tidy(float scale)
        {
            // Plates of units on stage stay where they are, so the others have to see to it.
            int Weight(Army a) => (pieces[a].staged ? 2000000 : 0) + (a == Selected ? 1000000 : 0) + (a.Battle != null ? 100000 : 0) + (a.Owner == Viewer ? 10000 : 0) + (a.General != null ? 3000 : 0) + (a.IsFleet ? 0 : 1500) + a.Size;
            crowd.Sort((x, y) => Weight(x.army) != Weight(y.army) ? Weight(y.army).CompareTo(Weight(x.army)) : x.army.Id.CompareTo(y.army.Id));
            taken.Clear();
            foreach (var sign in Signs) taken.Add((sign, Nothing, null, -1, false));
            var plate = new Vector2(PlateWidth + .7f, PlateHeight + .7f);
            foreach (var (_, p) in crowd) p.extra = 0;
            foreach (var (a, p) in crowd)
            {
                // A general stands to the left of the plate.
                float room = Left(a);
                var own = room > 0 ? new Vector2(plate.x, a.General != null ? FaceHigh : BadgeHigh) : plate;
                Rect At(Vector2 size, float middle, Vector2 aside) => new(p.at - p.nudge * scale + (aside + new Vector2(-room, middle) - size / 2) * scale, (size + new Vector2(room, 0)) * scale);
                p.merged = false;
                p.wanted = Vector2.zero;
                if (p.staged)
                {
                    p.figure = false;
                    var spot = At(own, PlateY, Vector2.zero);
                    // On a turned map a side may stand behind the sign of the city or behind the other one.
                    if (MapTurn.Turned && !Clear(spot))
                        foreach (var way in Nudges)
                        {
                            var other = At(own, PlateY, Vector2.Scale(way, plate));
                            if (!Clear(other)) continue;
                            (spot, p.wanted) = (other, Vector2.Scale(way, plate));
                            break;
                        }
                    taken.Add((spot, Nothing, p, a.Owner, a.IsFleet));
                    continue;
                }
                // What stands on the plate, up to this height.
                Rect Top(Vector2 aside, float high, float by) => new(p.at - p.nudge * scale + (aside + new Vector2(-Size * .42f * by, Bottom + plate.y)) * scale, new Vector2(Size * .84f * by, high - plate.y) * scale);
                // It stands right on the sign of its city.
                float middle = Bottom + own.y / 2;
                var box = At(own, middle, Vector2.zero);
                var reach = new Vector2(2 * plate.x, Height) * scale;
                around.Clear();
                foreach (var other in taken)
                {
                    var wide = new Rect(box.min - reach, box.size + 2 * reach);
                    if (other.box.Overlaps(wide) || other.top.Overlaps(wide)) around.Add(other);
                }
                bool Free(Rect box)
                {
                    foreach (var other in around) if (other.box.Overlaps(box) || other.top.Overlaps(box)) return false;
                    return true;
                }
                // How much of a plate others cover.
                float Lost(Rect box)
                {
                    float lost = 0;
                    foreach (var other in around)
                        lost += Mathf.Max(0, Mathf.Min(box.xMax, other.box.xMax) - Mathf.Max(box.xMin, other.box.xMin)) * Mathf.Max(0, Mathf.Min(box.yMax, other.box.yMax) - Mathf.Max(box.yMin, other.box.yMin));
                    return lost / (box.width * box.height);
                }
                p.figure = p.small = true;
                bool found = a == Selected || Free(box) && Free(Top(Vector2.zero, SmallHeight, SmallBy)) || Aside();
                if (!found)
                {
                    p.figure = false;
                    found = Free(box) || Aside();
                }
                if (!found && Lost(box) <= Bearable)
                {
                    // Better a covered corner than an army that seems to be somewhere else.
                    found = true;
                    var top = Top(Vector2.zero, SmallHeight, SmallBy);
                    p.figure = !around.Exists(other => other.box.Overlaps(top));
                }
                if (!found)
                {
                    var host = Host(box, a);
                    if (host != null)
                    {
                        p.merged = true;
                        host.extra += a.Size;
                        continue;
                    }
                }
                if (!found && a.IsFleet)
                {
                    // At least its flag looks out from behind the army in the harbour.
                    p.wanted = new Vector2(-plate.x * .55f, 0);
                    box.position += p.wanted * scale;
                }
                taken.Add((box, p.figure ? Top(p.wanted, SmallHeight, SmallBy) : Nothing, p, a.Owner, a.IsFleet));

                bool Aside()
                {
                    int home = Under(p.at - p.nudge * scale);
                    foreach (var step in a.IsFleet ? FleetSteps : Steps)
                        foreach (var way in Nudges)
                        {
                            var by = Vector2.Scale(way, step * plate);
                            if (by == Vector2.zero || by.magnitude * scale > (a.IsFleet ? 3 * Astray : Astray)) continue;
                            var other = At(own, middle, by);
                            if (!Free(other) || p.figure && !Free(Top(by, SmallHeight, SmallBy)) || !AtHome(p.at + (by - p.nudge + new Vector2(0, PlateY)) * scale, home, a.IsFleet)) continue;
                            (box, p.wanted) = (other, by);
                            return true;
                        }
                    return false;
                }
            }
            for (int i = 0; i < taken.Count; i++)
            {
                var (box, top, p, owner, fleet) = taken[i];
                if (p == null || p.staged || !p.figure || p.wanted != Vector2.zero) continue;
                float wide = Size * .98f * scale, foot = box.yMin + (PlateHeight + .7f) * scale;
                var room = new Rect(box.xMax - (PlateWidth + .7f) / 2 * scale - wide / 2, foot, wide, (Height - PlateHeight - .7f) * scale);
                bool free = true;
                for (int k = 0; k < taken.Count && free; k++) free = k == i || !taken[k].box.Overlaps(room) && !taken[k].top.Overlaps(room);
                if (!free && (Selected == null || !pieces.TryGetValue(Selected, out var chosen) || chosen != p)) continue;
                p.small = false;
                taken[i] = (box, room, p, owner, fleet);
            }
            Covered.Clear();
            foreach (var t in taken)
            {
                if (t.piece == null) continue;
                Covered.Add(t.box);
                if (t.piece.figure) Covered.Add(t.top);
            }
            Tidied?.Invoke();
        }

        /// <summary>Whether an army of one province may be drawn here: not on the sea, nor in another country. Fleets keep to the water.</summary>
        bool AtHome(Vector2 at, int home, bool fleet)
        {
            int here = Under(at);
            if (fleet) return here < 0;
            return here == home || home >= 0 && here >= 0 && world.OwnerOf(here) == world.OwnerOf(home);
        }

        // In plates; ships have more room.
        static readonly float[] Steps = { .5f, 1 }, FleetSteps = { .5f, 1, 1.4f, 2 };

        bool Clear(Rect box)
        {
            foreach (var other in taken) if (other.box.Overlaps(box) || other.top.Overlaps(box)) return false;
            return true;
        }

        Piece Host(Rect box, Army guest)
        {
            // Look a little further than the plate itself: the ones beside it were nudged there.
            var near = new Rect(box.min - box.size, box.size * 3);
            Piece best = null;
            float least = float.MaxValue;
            foreach (var other in taken)
            {
                if (other.owner != guest.Owner || other.fleet != guest.IsFleet || !other.box.Overlaps(near)) continue;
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
            var spot = Point(a) + Near(a, p.shift * (Size * scale)) + p.nudge * scale;
            bool staged = Stages.PlateOf(a, out var plateAt, out int before) || Sea.PlateOf(a, out plateAt);
            if (staged) spot = plateAt + (new Vector2(before * (PlateWidth + 1), -PlateY) + p.nudge) * scale;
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
            if (a.Rank > 0 && !p.badge) p.badge = art.Place(null, p.root, Vector2.zero, BadgeSize, Order + 3);
            if (p.badge)
            {
                if (p.rank != a.Rank)
                {
                    p.rank = a.Rank;
                    p.badge.enabled = p.rank > 0;
                    if (p.rank > 0) p.badge.sprite = art.Badge(p.rank);
                }
                p.badge.transform.localPosition = new Vector3(-PlateWidth / 2 - BadgeRoom / 2 - (a.General != null ? FaceRoom : 0), PlateY);
            }
            int size = a.Size;
            bool ship = world.AtSea(a) && world.BoardingLeft(a) <= 0;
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
            if (p.size != size || p.ship != ship || p.ride != ride || p.first != first || p.behind != behind || p.drawnSmall != p.small)
            {
                p.ride = ride;
                p.drawnSmall = p.small;
                p.first = first;
                p.behind = behind;
                p.size = size;
                p.ship = ship;
                LiveFigure.Look Look(Unit u) => ship ? LiveFigure.Look.Landing : u switch
                {
                    Unit.Tank => LiveFigure.Look.Tank, Unit.Infantry => ride ? LiveFigure.Look.Truck : LiveFigure.Look.Squad,
                    Unit.Artillery => ride ? LiveFigure.Look.Tow : LiveFigure.Look.Gun, Unit.Warship => LiveFigure.Look.Ship, _ => LiveFigure.Look.Flak
                };
                // A big army shows a second squad, tank or ship behind the first; guns and air defence always show.
                bool many = size > (a.IsFleet ? 1 : ManyFrom) || !ship && behind != first;
                float width = ship || a.IsFleet ? Size * 1.4f : first == Unit.Infantry && !ride ? Size * 1.02f : Size * 1.15f, y = first != Unit.Infantry || ship || ride ? UnitY - Size * .12f : UnitY;
                float by = p.small ? SmallBy : 1;
                Vector2 Stand(float x, float up) => new(x * by, Deck + (up - Deck) * by);
                p.second.Wear(Look(behind), Stand(Size * .24f, y + Size * .2f), width * .86f * by, a.Owner);
                p.unit.Wear(Look(first), Stand(many ? -Size * .12f : 0, y), width * by, a.Owner);
                p.many = many;
            }
            bool alone = p.figure && (a.IsFleet || a.OnRoad || a.Battle != null || !Crowded(a.From));
            p.unit.Enabled = alone;
            p.second.Enabled = alone && p.many;
            if (p.figure) Steer(a, p);
            float health = (float)world.HealthOf(a);
            bool hurt = health < .995f || a.Battle != null;
            if (p.health.activeSelf != hurt) p.health.SetActive(hurt);
            if (!hurt) return;
            p.bar.localPosition = new Vector3(.15f, 0);
            p.bar.localScale = new Vector3((BarWidth - .3f) * health, BarHeight - .3f, 1);
            p.bar.GetComponent<MeshRenderer>().sharedMaterial = health < .4f ? barLow : barFill;
        }

        /// <summary>Armies side by side stay close to where they are, however far away the camera is.</summary>
        Vector2 Near(Army a, Vector2 shift) => !a.OnRoad && Aside(a.From) ? shift : Vector2.ClampMagnitude(shift, Astray);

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
        /// <summary>Where the units stand on the plate.</summary>
        const float Deck = Bottom + PlateHeight * .62f;
        const float UnitY = Deck + Size / 2;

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
        internal static Mesh Plate(float width, float height, float cut)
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

        // The first of each pair are places in the upright layer, the second ones on the map; see MapTurn.
        Vector2 Center(int province) => MapTurn.In(Ground(province));
        Vector2 Ground(int province) => new(data.provinces[province].x, data.provinces[province].y);
        public Vector2 Point(Army a) => MapTurn.In(OnMap(a));
        public Vector2 OnMap(Army a)
        {
            var (x, y) = world.PointOf(a);
            return new Vector2((float)x, (float)y) / 100;
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            foreach (var p in pieces.Values)
            {
                p.at = spin.Of(p.at);
                p.seen = spin.Of(p.seen);
                (p.course, p.heading, p.aim, p.foeward) = (spin.Heading(p.course), spin.Heading(p.heading), spin.Heading(p.aim), spin.Heading(p.foeward));
            }
            Stages.Turn(spin);
            Sea.Turn(spin);
            Raids.Turn(spin);
            smoke.Turn(spin);
            nextTidy = 0;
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
                Add(OnMap(a));
                if ((OnMap(a) - Ground(a.To)).sqrMagnitude > 1e-6f) Leg(a.From, a.To, world.ProgressOf(a));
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
