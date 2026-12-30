using System;
using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// The towns seen from close up: they grow with their buildings, burn in a war and are put up again.
    /// All of it is for the eye only; the rules know nothing of the damage.
    /// </summary>
    public class Cities
    {
        /// <summary>A block of houses or a building.</summary>
        class Part
        {
            public int id;
            public Vector2 at;
            public bool big, flip;
            /// <summary>Its picture and the one it takes over from.</summary>
            public string key, old;
            public float born = -9, ruin, siteAlpha, hitReal = -99;
            public bool ruined, site;
            public double hitAt, mendAt;
            public SpriteRenderer main, over, crane;
        }

        class Car
        {
            public bool along;
            public int lane, way;
            public float at, pace;
            public SpriteRenderer body;
        }

        class Town
        {
            public int province;
            public Vector2 home, center;
            /// <summary>The same places, and those of the buildings, on the map; see <see cref="MapTurn"/>.</summary>
            public Vector2 homeMap, centerMap;
            public readonly Vector2[] slotsMap = new Vector2[Great + 1];
            public Vector2[] villagesMap;
            /// <summary>Land all around: the town keeps its place above or below the name however the map is turned.</summary>
            public bool stays;
            public float scale;
            /// <summary>One for every building, one for the works and one for a great work.</summary>
            public readonly Vector2[] slots = new Vector2[Great + 1];
            /// <summary>The place of the great work has been chosen; most towns never need one.</summary>
            public bool sited;
            /// <summary>Real time before which nothing is seen of a strike whose bombs still fall.</summary>
            public float untouched;
            public bool flip;
            public readonly Dictionary<int, Part> parts = new();
            public readonly List<Car> cars = new();
            public SpriteRenderer[] villages;
            public Transform root;
            public float alpha;
            public bool shown, own;
            public double nextShot, lastHit;
            public float nextReal, lastShell;
            public Battle battle;
            public int ruins;
        }

        class Takeoff
        {
            public Flight flight;
            public Town town;
            public float start;
            public Vector2 from, to;
            public SpriteRenderer[] jets;
        }

        class Walker
        {
            public Vector2 from, to;
            public Town town;
            public float start;
            public SpriteRenderer body;
        }

        class Tag
        {
            public Transform root;
            public Vector2 at;
            public Town town;
            public int building;
            public float start;
            public TextMeshPro text;
            public SpriteRenderer[] plates;
        }

        class Shell
        {
            public Vector2 from;
            public Part to;
            public Town town;
            public float start;
            public SpriteRenderer body;
        }

        const float K = BattleEffects.Point, ModelUnit = 44, Street = 1.6f;
        const float Grow = .45f, RollSeconds = 1.6f, RollGap = .18f, WalkSeconds = 2.1f, TagSeconds = 2.6f, ShellSeconds = .9f;
        /// <summary>The direction all runways point in.</summary>
        public const float RunwayHead = -.39f;
        const int MostRuins = 6, FirstBlock = 10;
        /// <summary>The refinery or steelworks everybody sees; the rules know how badly it is hit.</summary>
        const int Works = Balance.BuildingCount;
        /// <summary>A nuclear plant, a great port or a space base.</summary>
        const int Great = Works + 1;
        /// <summary>It burns while the damage is above this; below it the cranes come.</summary>
        const double WorksBurn = .2;
        const double MendFrom = 6 * World.Hour, MendUntil = 24 * World.Hour, CraneTime = 3 * World.Hour, FireTime = 4 * World.Hour;

        // Places in points around the middle of the town, y up.
        static readonly Vector2[] Slots = { new(-168, 152), new(-196, -136), new(98, 166), new(204, -140), new(0, -150), new(260, 0) };
        public static string NameOf(Building b, int level) => Names[(int)b] + level;
        static readonly string[] Names = { "sanayi", "kisla", "fabrika", "hava", "sur", "tersane" };
        const float NameBelow = 118, FortRoom = 78, BattleBelow = 235;
        static readonly Vector2 TownHalf = new(148, 81), BuildingHalf = new(94, 50);
        /// <summary>Square kilometres.</summary>
        const float Tiny = 1500;
        static readonly float[] Scales = { 1, .88f, .76f, .66f, .56f, .47f };

        /// <summary>What stands on the blocks as the town grows; later stages replace earlier ones.</summary>
        static readonly (int x, int y, string key)[][] Stages =
        {
            new[] { (0, 0, "meydan"), (1, 0, "ev1"), (0, -1, "ev2") },
            new[] { (-1, 0, "ev1"), (0, 1, "ev2"), (1, -1, "ap1") },
            new[] { (-1, 1, "ev1"), (-1, -1, "ap2"), (0, -1, "ap1") },
            new[] { (1, 1, "park"), (1, 0, "ku1"), (0, 1, "ku2"), (-1, 0, "ap2"), (-1, 1, "ev2") }
        };

        static readonly Dictionary<string, Vector3[]> Chimneys = new()
        {
            ["sanayi1"] = new Vector3[] { new(.4f, .4f, 1.35f) },
            ["sanayi2"] = new Vector3[] { new(.78f, .6f, 1.9f), new(1.08f, .55f, 1.6f) },
            ["sanayi3"] = new Vector3[] { new(.33f, .3f, 1.9f), new(.63f, .25f, 1.6f), new(1, .75f, 2.2f) },
            ["fabrika2"] = new Vector3[] { new(1.2f, .7f, 1.45f) },
            ["fabrika3"] = new Vector3[] { new(1.35f, 1, 1.7f), new(1.6f, .85f, 1.45f) }
        };
        static readonly Vector3[] Towers = { new(-.95f, 1, 1.5f), new(.1f, 1.1f, 1.35f) };
        /// <summary>Red lamps for the planes.</summary>
        static readonly Dictionary<string, Vector3[]> Beacons = new()
        {
            ["sanayi2"] = Chimneys["sanayi2"], ["sanayi3"] = Chimneys["sanayi3"],
            ["petrol"] = new Vector3[] { new(1.3f, .95f, 2.2f) },
            ["hava3"] = new Vector3[] { new(-1.35f, .35f, 1.45f) },
            ["ku1"] = new Vector3[] { new(-.32f, .32f, 1.8f) },
            ["ku2"] = new Vector3[] { new(.28f, .3f, 2.05f) }
        };
        static readonly Vector2[] BigFires = { new(-34, -2), new(30, 10), new(4, -16) }, SmallFires = { new(-8, 10), new(14, -2) }, WorksFires = { new(-40, 12), new(30, 20) };
        static readonly Color[] Paints = { new(.91f, .9f, .85f), new(.72f, .25f, .18f), new(.24f, .29f, .35f), new(.82f, .64f, .25f), new(.56f, .6f, .61f) };

        readonly MapData data;
        readonly GameArt art;
        readonly Transform root, front;
        readonly Night night;
        readonly LandMask mask;
        readonly Camera cam;
        readonly BattleEffects effects;
        readonly Material material, carMaterial;
        readonly Sprite carSprite, plate;
        readonly Town[] towns;
        readonly List<Town> shown = new();
        readonly List<Takeoff> rolls = new();
        readonly List<Walker> walkers = new();
        readonly List<Tag> tags = new();
        readonly List<Shell> shells = new();
        readonly List<(float at, Action act)> later = new();
        readonly List<Part> choice = new();
        readonly List<SpriteRenderer> lamps = new();
        int lampsUsed;
        World world;
        double lastTime;
        float speed, moved;
        bool near;

        public Func<Battle, bool> Seen = _ => false;
        public Func<Army, Army, bool> Sees = (_, _) => false;
        public Func<Flight, bool> SeesFlight = _ => false;
        /// <summary>Seconds until bombs on their way hit this army.</summary>
        public Func<Army, float> ImpactIn = _ => 0;
        /// <summary>The same for the works of a province.</summary>
        public Func<int, float> ImpactOn = _ => 0;
        /// <summary>Where an attacker of this battle can be seen firing from.</summary>
        public Func<Battle, int, Vector2?> Attacker = (_, _) => null;
        public event Action<BattleSound, Vector2> Heard;
        /// <summary>A name has to make room, or may come back.</summary>
        public event Action Moved;
        public int Viewer { get; set; }

        public Cities(MapData data, MapDraw draw, GameArt art, Transform parent, Night night, LandMask mask, Camera cam)
        {
            this.data = data;
            this.art = art;
            this.night = night;
            this.mask = mask;
            this.cam = cam;
            towns = new Town[data.provinces.Length];
            root = new GameObject("Yaşayan şehirler").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = MapDraw.OrderCity;
            effects = new BattleEffects(root, art, night);
            front = new GameObject("Bina etiketleri").transform;
            front.SetParent(parent, false);
            material = art.CityMaterial();
            carSprite = CarPicture();
            carMaterial = art.SceneMaterial(carSprite.texture);
            plate = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(.5f, .5f), Texture2D.whiteTexture.width, 0, SpriteMeshType.FullRect);
            root.gameObject.SetActive(false);
            front.gameObject.SetActive(false);
        }

        public void Bind(World match)
        {
            world = match;
            lastTime = match.Time;
            world.ProvinceChanged += p => Sync(p, true);
            world.ProvinceCaptured += (p, _, _) => Sync(p, false);
            world.BuildingFinished += OnBuilt;
            world.UnitFinished += OnTrained;
            world.FlightStarted += OnFlight;
            world.Shelled += (guns, target) =>
            {
                if (!Sees(guns, target) || target.IsFleet || target.OnRoad || Random.value > .35f) return;
                int p = target.From;
                Later(1, () => HitAny(p, false));
            };
            world.WorksStruck += OnWorksStruck;
            world.AirStruck += (f, target, _) =>
            {
                if (!SeesFlight(f) || target.IsFleet || target.OnRoad) return;
                int p = target.From;
                // How long the bombs still fall is only known once the raid is under way.
                Later(0, () => Later(ImpactIn(target) + .7f, () =>
                {
                    HitAny(p, true);
                    if (Random.value < .5f) Later(.3f, () => HitAny(p, false));
                }));
            };
        }

        /// <summary>The bombs hit when they do on the screen, not when the rules say so.</summary>
        void OnWorksStruck(Flight f, int p, int lost)
        {
            if (towns[p] == null || !SeesFlight(f) || f.Count == 0) return;
            towns[p].untouched = Time.unscaledTime + .5f;
            Later(0, () =>
            {
                float wait = ImpactOn(p);
                towns[p].untouched = Time.unscaledTime + wait;
                Later(wait, () => Explode(towns[p]));
            });
        }

        void Explode(Town t)
        {
            if (!t.shown || !(world.IsSite(t.province) && t.parts.TryGetValue(Great, out var p)) && !t.parts.TryGetValue(Works, out p)) return;
            float k = 1.15f * t.scale;
            for (int i = 0; i < 3; i++)
            {
                var at = p.at + new[] { new Vector2(-34, 4), new Vector2(26, 22), new Vector2(2, -12) }[i] * (t.scale * K);
                Later(i * .16f, () =>
                {
                    effects.Flash(at + new Vector2(0, 14) * K, 300 * k * .62f, .16f);
                    effects.Fireball(at + new Vector2(0, 14) * K, .7f * k, 16);
                    effects.Hit(at, .8f * k);
                    Later(.25f, () => effects.Smoke(at + new Vector2(0, 26) * K, 9, true, 78 * k, 30, 3.4f, .75f));
                    Heard?.Invoke(BattleSound.Blast, at);
                });
            }
        }

        void Later(float seconds, Action act) => later.Add((Time.unscaledTime + seconds, act));

        // ---- What the rest of the map asks ----

        /// <summary>Whether armies stand below the name of this province, because its town is above it.</summary>
        public bool ArmyAside(int province) => near && Of(province).home.y > Of(province).center.y;

        /// <summary>How much lower the name stands, in map units, because walls are in front of the town.</summary>
        public float Drop(int province)
        {
            if (!near || world == null) return 0;
            var t = Of(province);
            return ArmyAside(province) && t.parts.TryGetValue((int)Building.Fort, out var fort) && (fort.key != null || fort.site) ? FortRoom * t.scale * K : 0;
        }

        /// <summary>How far from the middle of the province its battles are fought.</summary>
        public Vector2 BattleAside(int province) => near ? FieldAside(province) : Vector2.zero;

        /// <summary>The same as seen from close up, whatever the distance is now.</summary>
        public Vector2 FieldAside(int province)
        {
            var t = Of(province);
            return new Vector2(0, t.home.y > t.center.y ? -BattleBelow * K - Drop(province) : BattleBelow * K);
        }

        /// <summary>Where the refinery or steelworks of the province stands.</summary>
        public Vector2 WorksOf(int province) => Of(province).slots[Works];

        /// <summary>Where the great work of the province stands.</summary>
        public Vector2 ProjectOf(int province)
        {
            var t = Of(province);
            Site(t);
            return t.slots[Great];
        }

        /// <summary>What bombs are aimed at: a great work that still grows, or the works.</summary>
        public Vector2 TargetOf(int province) => world.IsSite(province) ? ProjectOf(province) : WorksOf(province);
        /// <summary>The bombs of a strike the rules already know of are still falling.</summary>
        public bool Untouched(int province) => towns[province] != null && Time.unscaledTime < towns[province].untouched;
        /// <summary>Whether a place in the upright layer lies on this province.</summary>
        public bool Within(int province, Vector2 at) => mask.ProvinceAt(MapTurn.Out(at)) == province;
        public float ScaleOf(int province) => Of(province).scale;

        /// <summary>Where the number of planes belongs.</summary>
        public Vector2? Hangar(int province)
        {
            if (!near) return null;
            var t = Of(province);
            return t.slots[(int)Building.Airbase] + new Vector2(0, 78 * t.scale) * K;
        }

        /// <summary>Where planes leave the ground and touch down, while the base is to be seen.</summary>
        public Vector2? Runway(int province) => Field(province, out _, out var to) ? to : null;

        public bool Rolling(Flight f)
        {
            foreach (var r in rolls) if (r.flight == f) return true;
            return false;
        }

        bool Field(int province, out Vector2 from, out Vector2 to)
        {
            from = to = default;
            var t = towns[province];
            if (!near || t == null || !t.shown || !t.parts.TryGetValue((int)Building.Airbase, out var p) || p.key == null) return false;
            var (half, y) = p.key == "hava1" ? (1.1f, -.45f) : p.key == "hava2" ? (1.5f, -.55f) : (1.85f, -.95f);
            from = Spot(t, p.at, new Vector3(-half, y));
            to = Spot(t, p.at, new Vector3(half, y));
            return true;
        }

        // ---- Where everything stands ----

        /// <summary>A place in the model on the map.</summary>
        static Vector2 Spot(Town t, Vector2 at, Vector3 v) =>
            at + new Vector2(.8f * v.x + .6f * v.y, -.5485f * (.6f * v.x - .8f * v.y) + .836f * v.z) * (ModelUnit * t.scale * K);

        Town Of(int province) => towns[province] ??= Settle(province);

        static readonly Vector2[] Rim = { new(0, 0), new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(.5f, .5f), new(-.5f, .5f), new(.5f, -.5f), new(-.5f, -.5f) };

        /// <summary>The share of an area that lies outside the province.</summary>
        float Outside(int province, Vector2 at, Vector2 half)
        {
            int outside = 0;
            foreach (var r in Rim) if (mask.ProvinceAt(at + Vector2.Scale(r, half)) != province) outside++;
            return (float)outside / Rim.Length;
        }

        /// <summary>Finds room for the town and its buildings inside the borders, as large and as close to the name as possible.</summary>
        Town Settle(int province)
        {
            var p = data.provinces[province];
            var t = new Town { province = province, center = new Vector2(p.x, p.y) };
            const int inland = (int)Building.Shipyard;
            float best = float.MaxValue;
            // On an island as small as this everything reaches into the water: at least little of it does.
            bool tiny = p.area < Tiny;
            foreach (float s in Scales)
            {
                if (tiny && s > Scales[^1]) continue;
                float unit = s * K;
                for (int y = -8; y <= 8; y++)
                    for (int x = -8; x <= 8; x++)
                    {
                        var aside = new Vector2(x, y) * (45 * K);
                        float cost = (1 - s) * 3.5f + aside.magnitude * 1.1f;
                        // Beside the name rather than on it.
                        var home = t.center + new Vector2(0, NameBelow * unit) + aside;
                        var gap = home - t.center;
                        if (Mathf.Abs(gap.x) < TownHalf.x * unit && Mathf.Abs(gap.y) < (TownHalf.y + 30) * unit) cost += .8f;
                        if (cost >= best) continue;
                        cost += 6 * Outside(province, home, TownHalf * unit);
                        for (int b = 0; b < inland && cost < best; b++) cost += 1.1f * Outside(province, home + Slots[b] * unit, BuildingHalf * unit);
                        if (cost >= best) continue;
                        best = cost;
                        t.home = home;
                        t.scale = s;
                    }
            }
            float k = t.scale * K;
            var taken = new List<(Vector2 at, Vector2 half)> { (t.home, TownHalf * k) };
            bool Free(Vector2 at)
            {
                foreach (var other in taken)
                {
                    var d = at - other.at;
                    var room = other.half + BuildingHalf * k;
                    if (Mathf.Abs(d.x) / room.x + Mathf.Abs(d.y) / room.y < 1.15f) return false;
                }
                return true;
            }
            for (int pass = 0; pass < 2; pass++)
                for (int b = 0; b < inland; b++)
                {
                    var at = t.home + Slots[b] * k;
                    bool fits = Outside(province, at, BuildingHalf * k) < .12f;
                    if (fits != (pass == 0)) continue;
                    if (!fits)
                    {
                        // Its place lies over the border: the nearest free one takes over.
                        float least = Outside(province, at, BuildingHalf * k) * 3;
                        var wanted = at;
                        for (int ring = 3; ring <= 12; ring++)
                            for (int i = 0; i < 20; i++)
                            {
                                float a = i * Mathf.PI / 10;
                                var q = t.home + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .8f) * (ring * 50 * k);
                                float cost = Outside(province, q, BuildingHalf * k) * 3 + (q - wanted).magnitude * .25f;
                                if (cost >= least || !Free(q)) continue;
                                least = cost;
                                at = q;
                            }
                    }
                    t.slots[b] = at;
                    taken.Add((at, BuildingHalf * k));
                }
            t.slots[inland] = t.home + Slots[inland] * k;
            if (world != null && world.HasHarbour(province))
            {
                Dock(t, Free);
                taken.Add((t.slots[inland], BuildingHalf * k));
            }
            if (world != null && world.HasWorks(province)) Found(t, Free);
            (t.homeMap, t.centerMap) = (t.home, t.center);
            t.slots.CopyTo(t.slotsMap, 0);
            // Room for the town on every side of the name.
            float far = (t.home - t.center).magnitude, wet = 0;
            for (int i = 0; i < 8; i++) wet += Outside(province, t.center + new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)) * far, TownHalf * k) / 8;
            t.stays = wet < .06f;
            Lay(t);
            return t;
        }

        /// <summary>Houses always show the same face, so the town turns as little as its land allows; what stands apart goes with the ground.</summary>
        static void Lay(Town t)
        {
            t.center = MapTurn.In(t.centerMap);
            t.home = t.stays ? t.center + (t.homeMap - t.centerMap) : MapTurn.In(t.homeMap);
            float k = t.scale * K;
            for (int i = 0; i < t.slots.Length; i++)
            {
                var off = t.slotsMap[i] - t.homeMap;
                bool own = i < Works && i != (int)Building.Shipyard && (off - Slots[i] * k).sqrMagnitude < 1e-6f;
                if (t.stays && own)
                {
                    t.slots[i] = t.home + off;
                    continue;
                }
                var at = MapTurn.In(t.slotsMap[i]);
                if (MapTurn.Turned)
                {
                    // Not on the houses.
                    var d = at - t.home;
                    float room = Mathf.Abs(d.x) / ((TownHalf.x + BuildingHalf.x) * k) + Mathf.Abs(d.y) / ((TownHalf.y + BuildingHalf.y) * k);
                    if (room is > .01f and < .85f) at = t.home + d * (.85f / room);
                }
                t.slots[i] = at;
            }
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            foreach (var t in towns)
            {
                if (t == null) continue;
                Array.Copy(t.slots, before, before.Length);
                Lay(t);
                foreach (var p in t.parts.Values)
                {
                    var step = (Vector3)(PlaceOf(t, p) - p.at);
                    p.at += (Vector2)step;
                    if (p.main) p.main.transform.localPosition += step;
                    if (p.over) p.over.transform.localPosition += step;
                    if (p.crane) p.crane.transform.localPosition += step;
                }
                for (int i = 0; t.villages != null && i < t.villages.Length; i++)
                {
                    var at = MapTurn.In(t.villagesMap[i]);
                    t.villages[i].transform.localPosition = at;
                    t.villages[i].sortingOrder = Order(at.y);
                }
                if (!t.shown) continue;
                var field = t.slots[(int)Building.Airbase] - before[(int)Building.Airbase];
                foreach (var r in rolls) if (r.town == t) (r.from, r.to) = (r.from + field, r.to + field);
                var yard = t.slots[(int)Building.Factory] - before[(int)Building.Factory];
                foreach (var w in walkers) if (w.town == t) (w.from, w.to) = (w.from + yard, w.to + yard);
                foreach (var g in tags) if (g.town == t) g.at += t.slots[g.building] - before[g.building];
            }
            foreach (var s in shells) s.from = spin.Of(s.from);
            effects.Turn(spin);
        }

        readonly Vector2[] before = new Vector2[Great + 1];

        static Vector2 PlaceOf(Town t, Part p) => p.big ? t.slots[p.id] : Spot(t, t.home, new Vector3((p.id - FirstBlock) / 3 - 1, (p.id - FirstBlock) % 3 - 1) * Street);

        /// <summary>The works stand below the name, or as close to that as town, armies and borders allow.</summary>
        void Found(Town t, Func<Vector2, bool> free)
        {
            float k = t.scale * K, least = float.MaxValue;
            var wanted = t.center + new Vector2(.12f, -.78f);
            // Its armies stand on one side of the name and its battles behind them.
            var crowd = t.center + new Vector2(0, t.home.y > t.center.y ? -.65f : .65f);
            for (int y = -20; y <= 20; y++)
                for (int x = -20; x <= 20; x++)
                {
                    var at = wanted + new Vector2(x, y) * .12f;
                    float cost = (at - wanted).magnitude;
                    if (cost >= least) continue;
                    var d = at - crowd;
                    if (Mathf.Abs(d.x) < .5f + BuildingHalf.x * k && Mathf.Abs(d.y) < .7f + BuildingHalf.y * k) cost += 2;
                    if (Mathf.Abs(at.x - t.center.x) < .5f + BuildingHalf.x * k && Mathf.Abs(at.y - t.center.y) < .2f + BuildingHalf.y * 1.4f * k) cost += 2;
                    if (!free(at)) cost += 3;
                    if (cost >= least) continue;
                    cost += 9 * Outside(t.province, at, BuildingHalf * k);
                    // A small island has no room for it: then in the water beside it, not on the neighbour's land.
                    if (cost >= least) continue;
                    foreach (var r in Rim) if (mask.ProvinceAt(at + Vector2.Scale(r, BuildingHalf * k)) is >= 0 and var land && land != t.province) cost += 12f / Rim.Length;
                    if (cost >= least) continue;
                    least = cost;
                    t.slots[Works] = at;
                }
        }

        /// <summary>A great work stands below the town with room around it, or as close to that as everything else allows.</summary>
        void Site(Town t)
        {
            if (t.sited) return;
            t.sited = true;
            float k = t.scale * K, least = float.MaxValue;
            var half = BuildingHalf * (1.25f * k);
            var middle = t.centerMap;
            bool above = t.homeMap.y > middle.y;
            var wanted = middle + new Vector2(0, above ? -1.35f : 1.35f);
            // Its armies stand on one side of the name.
            var crowd = middle + new Vector2(0, above ? -.5f : .5f);
            for (int y = -22; y <= 22; y++)
                for (int x = -22; x <= 22; x++)
                {
                    var at = wanted + new Vector2(x, y) * .12f;
                    float cost = (at - wanted).magnitude;
                    if (cost >= least) continue;
                    bool On(Vector2 other, Vector2 size) => Mathf.Abs(at.x - other.x) / (half.x + size.x) + Mathf.Abs(at.y - other.y) / (half.y + size.y) < 1.15f;
                    if (On(t.homeMap, TownHalf * k)) cost += 4;
                    for (int i = 0; i < Great; i++) if ((i != Works || world.HasWorks(t.province)) && (i != (int)Building.Shipyard || world.HasHarbour(t.province)) && On(t.slotsMap[i], BuildingHalf * k)) cost += 3;
                    if (Mathf.Abs(at.x - crowd.x) < .45f + half.x && Mathf.Abs(at.y - crowd.y) < .4f + half.y) cost += 2;
                    if (Mathf.Abs(at.x - middle.x) < .5f + half.x && Mathf.Abs(at.y - middle.y) < .2f + half.y * 1.4f) cost += 2;
                    if (cost >= least) continue;
                    cost += 9 * Outside(t.province, at, half);
                    if (cost >= least) continue;
                    foreach (var r in Rim) if (mask.ProvinceAt(at + Vector2.Scale(r, half)) is >= 0 and var land && land != t.province) cost += 12f / Rim.Length;
                    if (cost >= least) continue;
                    least = cost;
                    t.slotsMap[Great] = at;
                }
            Lay(t);
        }

        /// <summary>The shipyard lies on the shore, its slip towards the water.</summary>
        void Dock(Town t, Func<Vector2, bool> free)
        {
            var (hx, hy) = world.HarbourOf(t.province);
            var harbour = new Vector2((float)hx, (float)hy) / 100;
            float k = t.scale * K, least = float.MaxValue;
            const float step = .1f;
            // First a good place near the town, then one near the harbour, then whatever there is.
            for (int pass = 0; pass < 4 && least == float.MaxValue; pass++)
            {
                bool strict = pass < 2;
                var middle = pass == 0 ? t.home : harbour;
                for (int y = -32; y <= 32; y++)
                    for (int x = -32; x <= 32; x++)
                    {
                        var at = middle + new Vector2(x, y) * step;
                        if (mask.ProvinceAt(at) != t.province || pass < 3 && !free(at)) continue;
                        float far = strict ? (at - t.home).magnitude + (at - harbour).magnitude * .35f : (at - harbour).magnitude;
                        if (far >= least) continue;
                        for (int side = 1; side >= -1; side -= 2)
                        {
                            var way = new Vector2(.8f * side, -.33f) * k;
                            if (!strict && side > 0 && mask.IsLand(at + way * 90)) continue;
                            if (strict && (mask.IsLand(at + way * 105) || mask.IsLand(at + way * 135) || mask.ProvinceAt(at - way * 55) != t.province || mask.ProvinceAt(at + way * 35) != t.province)) continue;
                            least = far;
                            t.slots[(int)Building.Shipyard] = at;
                            t.flip = side < 0;
                            break;
                        }
                    }
            }
        }

        // ---- What stands there ----

        /// <summary>Capitals are larger from the start; the rest comes from the buildings, which only their owner knows.</summary>
        int StageOf(int province, bool own)
        {
            int sum = 0;
            if (own) for (int b = 0; b < Balance.BuildingCount; b++) sum += world.LevelOf(province, (Building)b);
            return Mathf.Min(Stages.Length - 1, (data.provinces[province].capital ? 1 : 0) + (sum >= 2 ? 1 : 0) + (sum >= 5 ? 1 : 0) + (sum >= 9 ? 1 : 0));
        }

        void Sync(int province, bool show)
        {
            var t = towns[province];
            // A town nobody has looked at yet is put together when somebody does.
            if (t == null) return;
            bool own = world.OwnerOf(province) == Viewer;
            show &= own == t.own && t.shown;
            t.own = own;
            float drop = Drop(province);
            int stage = StageOf(province, own);
            var wanted = new Dictionary<int, string>();
            for (int i = 0; i <= stage; i++) foreach (var (x, y, key) in Stages[i]) wanted[FirstBlock + (x + 1) * 3 + y + 1] = key;
            var work = own ? world.ConstructionOf(province) : default;
            int wait = 0;
            for (int b = 0; b < Balance.BuildingCount; b++)
            {
                int level = own ? world.LevelOf(province, (Building)b) : 0;
                bool site = work.Active && work.what == b;
                if (level == 0 && !site && !t.parts.ContainsKey(b)) continue;
                var part = PartOf(t, b);
                part.site = site;
                Put(t, part, level > 0 ? Names[b] + level : null, show, 1.5f);
            }
            if (world.HasWorks(province)) Put(t, PartOf(t, Works), world.SpecialtyOf(province) == Rules.Resource.Oil ? "petrol" : "sanayi3", false, 1);
            int great = world.ProjectIn(province);
            if (great >= 0 && !world.KnowsProject(Viewer, world.OwnerOf(province), (Project)great)) great = -1;
            if (great >= 0 || t.parts.ContainsKey(Great))
            {
                Site(t);
                var part = PartOf(t, Great);
                bool grows = great >= 0 && world.IsSite(province);
                // The space base has cranes of its own.
                part.site = grows && great != (int)Project.Space;
                Put(t, part, great < 0 ? null : ProjectText.Picture((Project)great, !grows), show, 2);
            }
            for (int id = FirstBlock; id < FirstBlock + 9; id++)
            {
                wanted.TryGetValue(id, out string key);
                if (key == null && !t.parts.ContainsKey(id)) continue;
                var part = PartOf(t, id);
                if (part.key == key) continue;
                if (show && key != null)
                {
                    // One block after the other.
                    Later(.6f + wait++ * .5f, () => Put(t, part, key, t.shown, .7f));
                }
                else Put(t, part, key, false, 1);
            }
            if (Drop(province) != drop) Moved?.Invoke();
        }

        Part PartOf(Town t, int id)
        {
            if (t.parts.TryGetValue(id, out var part)) return part;
            part = new Part { id = id, big = id < FirstBlock, flip = id == (int)Building.Shipyard && t.flip };
            part.at = PlaceOf(t, part);
            return t.parts[id] = part;
        }

        void Put(Town t, Part part, string key, bool show, float dust)
        {
            if (part.key == key) return;
            part.old = show ? part.key : null;
            part.key = key;
            part.born = show ? Time.unscaledTime : -9;
            if (key == null && part.ruined)
            {
                part.ruined = false;
                t.ruins--;
            }
            if (show && key != null) effects.Puff(part.at, 12, dust * t.scale);
        }

        void OnBuilt(int province, Building b)
        {
            var t = towns[province];
            if (t == null || !t.shown || !t.own) return;
            int level = world.LevelOf(province, b);
            var tag = MakeTag(t.slots[(int)b] + new Vector2(0, (level > 2 ? 118 : 98) * t.scale) * K, GameText.Of(b), level);
            (tag.town, tag.building) = (t, (int)b);
            tags.Add(tag);
        }

        void OnTrained(int province, Unit u)
        {
            var t = towns[province];
            if (t == null || !t.shown || !t.own || Balance.TrainedIn(u) != Building.Factory || walkers.Count > 5) return;
            var at = t.slots[(int)Building.Factory];
            float k = t.scale * K;
            var body = art.Stand(art.Of(u), root, at, 62 * k, 0);
            walkers.Add(new Walker { town = t, from = at + new Vector2(-4, -34) * k, to = at + new Vector2(110, -72) * k, start = Time.unscaledTime, body = body });
        }

        void OnFlight(Flight f)
        {
            // When time flies nobody sees them start.
            if (speed > 300 || f.Phase == FlightPhase.Rearming || !SeesFlight(f) || !Field(f.Base, out var from, out var to)) return;
            var t = towns[f.Base];
            var r = new Takeoff { flight = f, town = t, start = Time.unscaledTime, from = from, to = to, jets = new SpriteRenderer[Mathf.Clamp(f.Count, 1, 3)] };
            // The runway lies between two of the sixteen pictures of a jet.
            for (int i = 0; i < r.jets.Length; i++)
            {
                r.jets[i] = art.Stand(art.Jet(14, 0), root, from, 44 * t.scale * K, BattleEffects.Above - 5);
                r.jets[i].transform.localRotation = Quaternion.Euler(0, 0, 6.4f);
                r.jets[i].enabled = false;
            }
            rolls.Add(r);
            Heard?.Invoke(BattleSound.Jet, from);
        }

        // ---- War ----

        void HitAny(int province, bool building)
        {
            var t = Of(province);
            if (t.parts.Count == 0) Sync(province, false);
            var part = Pick(t, building);
            if (part != null) Hit(t, part);
        }

        /// <summary>Something that still stands, if there is not enough in ruins already.</summary>
        Part Pick(Town t, bool building)
        {
            if (t.ruins >= MostRuins) return null;
            choice.Clear();
            foreach (var p in t.parts.Values) if (p.key != null && !p.ruined && p.id != Works && p.id != Great && p.big == building) choice.Add(p);
            if (choice.Count == 0) foreach (var p in t.parts.Values) if (p.key != null && !p.ruined && p.id != Works && p.id != Great) choice.Add(p);
            return choice.Count < 2 ? null : choice[Random.Range(0, choice.Count)];
        }

        void Hit(Town t, Part p)
        {
            if (p.ruined || p.key == null) return;
            p.ruined = true;
            p.hitAt = world.Time;
            p.hitReal = Time.unscaledTime;
            t.ruins++;
            Schedule(t);
            if (!t.shown)
            {
                p.ruin = 1;
                return;
            }
            float k = (p.big ? 1.25f : .8f) * t.scale;
            var at = p.at;
            effects.Flash(at + new Vector2(0, 14) * K, 300 * k * .62f, .16f);
            effects.Fireball(at + new Vector2(0, 14) * K, .62f * k, 14);
            effects.Hit(at + new Vector2(10, -8) * K, .8f * k);
            Later(.25f, () => effects.Smoke(at + new Vector2(0, 26) * K, 9, true, 72 * k, 30, 3, .7f));
            Heard?.Invoke(BattleSound.Blast, at);
        }

        /// <summary>Everything stands again a day after the last hit, one after the other.</summary>
        void Schedule(Town t)
        {
            t.lastHit = world.Time;
            int i = 0;
            foreach (var p in t.parts.Values)
                if (p.ruined && p.id != Works) p.mendAt = t.lastHit + MendFrom + (MendUntil - MendFrom) * ++i / t.ruins;
        }

        void Fight(float now, bool moving)
        {
            foreach (var b in world.Battles)
            {
                if (b.Province < 0 || b.Armies.Count < 2 || !Seen(b)) continue;
                var t = Of(b.Province);
                if (t.battle != b)
                {
                    t.battle = b;
                    t.nextShot = world.Time + World.Hour;
                    t.nextReal = now + 5;
                }
                // Nobody rebuilds under fire.
                if (t.ruins > 0 && world.Time - t.lastHit > World.Hour) Schedule(t);
                if (!moving || now < t.lastShell + 1.4f || world.Time < t.nextShot && !(t.shown && now >= t.nextReal)) continue;
                t.nextShot = world.Time + 1.5 * World.Hour;
                t.nextReal = now + Random.Range(7f, 12f);
                t.lastShell = now;
                if (t.parts.Count == 0) Sync(b.Province, false);
                var target = Pick(t, Random.value < .3f);
                if (target == null) continue;
                if (!t.shown || Attacker(b, b.Province) is not { } from)
                {
                    Hit(t, target);
                    continue;
                }
                effects.Flash(from + new Vector2(0, 20) * K, 90, .1f);
                Heard?.Invoke(BattleSound.Tank, from);
                var body = art.Place(MapShells.Streak, root, from, 34 * K, BattleEffects.Above - 4);
                shells.Add(new Shell { from = from + new Vector2(0, 20) * K, to = target, town = t, start = now, body = body });
            }
        }

        void Mend(Town t, float now)
        {
            if (t.ruins == 0) return;
            foreach (var p in t.parts.Values)
            {
                if (!p.ruined || p.id == Works || world.Time < p.mendAt) continue;
                p.ruined = false;
                t.ruins--;
                if (t.shown) effects.Puff(p.at, 12, (p.big ? 1.4f : .7f) * t.scale);
                else p.ruin = 0;
            }
        }

        // ---- Every picture ----

        public void Tick(float zoom, Vector2 eye, float clockSpeed)
        {
            night.Pools.Clear();
            if (world == null) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            speed = clockSpeed;
            if (world.Time != lastTime) moved = now;
            lastTime = world.Time;
            bool moving = now - moved < .3f, close = zoom < MapLabels.CloseFrom;
            if (close != near)
            {
                near = close;
                root.gameObject.SetActive(near);
                front.gameObject.SetActive(near);
                if (!near) Leave();
            }
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (later[i].at > now) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                act();
            }
            Fight(now, moving);
            foreach (var t in towns) if (t != null) Mend(t, now);
            if (!near) return;

            var half = new Vector2(zoom * cam.aspect + 1.7f, zoom + 1.5f);
            int raised = 0;
            for (int i = 0; i < towns.Length; i++)
            {
                var p = MapTurn.In(new Vector2(data.provinces[i].x, data.provinces[i].y));
                // The town is never far from the name.
                bool maybe = Mathf.Abs(p.x - eye.x) < half.x + 1.5f && Mathf.Abs(p.y - eye.y) < half.y + 1.5f;
                if (!maybe && (towns[i] == null || !towns[i].shown)) continue;
                var t = Of(i);
                bool show = maybe && Mathf.Abs(t.home.x - eye.x) < half.x && Mathf.Abs(t.home.y - eye.y) < half.y;
                if (show == t.shown) continue;
                // Not too many at once, or the picture stalls.
                if (show && ++raised > 2) continue;
                Show(t, show);
            }

            lampsUsed = 0;
            float smoking = 0;
            foreach (var t in shown)
                foreach (var p in t.parts.Values)
                    if (p.key != null && !p.ruined && Chimneys.TryGetValue(p.key, out var tops)) smoking += tops.Length * 7 + (p.key == "sanayi3" ? 12 : 0);
            // All chimneys share one set of clouds.
            float share = Mathf.Min(1, 95 / Mathf.Max(1, smoking));
            foreach (var t in shown) Live(t, now, dt, moving, share);
            for (int i = lampsUsed; i < lamps.Count; i++) if (lamps[i].enabled) lamps[i].enabled = false;
            Roll(now);
            Walk(now, dt);
            Fly(now);
            ShowTags(now, zoom);
        }

        void Show(Town t, bool show)
        {
            t.shown = show;
            if (!show)
            {
                shown.Remove(t);
                t.root.gameObject.SetActive(false);
                t.alpha = 0;
                foreach (var p in t.parts.Values)
                {
                    p.old = null;
                    p.born = -9;
                    p.ruin = p.ruined ? 1 : 0;
                }
                return;
            }
            shown.Add(t);
            if (!t.root)
            {
                t.root = new GameObject("Şehir " + data.provinces[t.province].name).transform;
                t.root.SetParent(root, false);
            }
            t.root.gameObject.SetActive(true);
            t.villages ??= Villages(t);
            Sync(t.province, false);
        }

        /// <summary>The map is seen from far away again.</summary>
        void Leave()
        {
            for (int i = shown.Count - 1; i >= 0; i--) Show(shown[i], false);
            effects.Clear();
            foreach (var r in rolls) foreach (var j in r.jets) UnityEngine.Object.Destroy(j.gameObject);
            foreach (var w in walkers) UnityEngine.Object.Destroy(w.body.gameObject);
            foreach (var t in tags) UnityEngine.Object.Destroy(t.root.gameObject);
            foreach (var s in shells)
            {
                UnityEngine.Object.Destroy(s.body.gameObject);
                Hit(s.town, s.to);
            }
            rolls.Clear();
            walkers.Clear();
            tags.Clear();
            shells.Clear();
        }

        static int Order(float y) => Mathf.RoundToInt(-y * 200);

        void Live(Town t, float now, float dt, bool moving, float share)
        {
            t.alpha = Mathf.MoveTowards(t.alpha, 1, dt * 4);
            float s = t.scale, unit = ModelUnit * s * K, dark = night.DarkAt(t.home), tint = world.Knows(Viewer, world.OwnerOf(t.province)) ? 1 : .74f;
            if (dark > 0) night.Pools.Add((t.home, 560 * s * K, .24f));
            foreach (var p in t.parts.Values)
            {
                if (p.id == Works) Hurt(t, p, now);
                p.ruin += Mathf.Clamp((p.ruined ? 1 : 0) - p.ruin, -dt * .8f, dt * 4);
                bool mending = p.ruined && now > p.hitReal + 8 && (p.id == Works ? world.DamageOf(t.province) < WorksBurn : world.Time > p.mendAt - CraneTime);
                p.siteAlpha = Mathf.MoveTowards(p.siteAlpha, p.site || mending ? 1 : 0, dt * 3);
                Draw(t, p, now, unit, tint);
                if (p.key == null && !p.site) continue;
                if (dark > 0 && p.big) night.Pools.Add((p.at, 330 * s * K, .26f));
                if (p.site || mending)
                {
                    if (moving && Random.value < dt * 5) effects.Puff(p.at, 1, .5f * s);
                    if (moving && Random.value < dt * 2.5f) effects.Sparks(p.at + new Vector2(Random.Range(-24, 14), Random.Range(8, 30)) * (s * K), 4, 50);
                }
                if (p.key == null) continue;
                if (p.ruined && !mending)
                {
                    float left = Mathf.Max(1 - (float)((world.Time - p.hitAt) / FireTime), 1 - (now - p.hitReal) / 15);
                    if (p.id == Works) foreach (var f in WorksFires) effects.Burn(p.at + f * (s * K), dt * .9f, Mathf.Clamp((float)world.DamageOf(t.province) * 1.6f, .3f, 1), .8f * s);
                    else if (left > 0) foreach (var f in p.big ? BigFires : SmallFires) effects.Burn(p.at + f * (s * K), dt * .55f, Mathf.Min(1, left * 3), .62f * s);
                }
                if (p.ruin > .4f) continue;
                if (Chimneys.TryGetValue(p.key, out var tops))
                {
                    foreach (var top in tops) if (Random.value < dt * 7 * share) effects.Fume(Spot(t, p.at, top), false, s);
                    if (p.key == "sanayi3") foreach (var top in Towers) if (Random.value < dt * 6 * share) effects.Fume(Spot(t, p.at, top), true, s);
                }
                if (dark > .2f && Beacons.TryGetValue(p.key, out var reds))
                    foreach (var red in reds) Lamp(Spot(t, p.at, red), 22 * s * K, dark * (.5f + .5f * Mathf.Sin(now * 4 + p.id * 2)), true);
            }
            Drive(t, dt, dark, unit, tint);
            var shade = new Color(tint, tint, tint, t.alpha);
            foreach (var v in t.villages) if (v.color != shade) v.color = shade;
        }

        /// <summary>The works are a ruin for as long as the rules say.</summary>
        void Hurt(Town t, Part p, float now)
        {
            bool hurt = world.DamageOf(t.province) > 0;
            p.mendAt = world.Time + world.RepairLeft(t.province);
            if (hurt == p.ruined || hurt && now < t.untouched) return;
            p.ruined = hurt;
            p.hitReal = now;
            // Seen for the first time it has been like this for long.
            if (t.alpha < 1) p.ruin = hurt ? 1 : 0;
            else if (!hurt) effects.Puff(p.at, 12, 1.4f * t.scale);
        }

        /// <summary>A few houses here and there around the town, where nothing else will stand.</summary>
        SpriteRenderer[] Villages(Town t)
        {
            var made = new List<SpriteRenderer>();
            var places = new List<Vector2>();
            float k = t.scale * K;
            for (int i = 0; i < 10 && made.Count < 7; i++)
            {
                float a = i * .9f + Roads.Chance(t.province, i) * .7f, far = 1.5f + Roads.Chance(t.province, i + 9) * 1.1f;
                var at = t.homeMap + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .8f) * far;
                if (Outside(t.province, at, new Vector2(.12f, .08f)) > 0 || Mathf.Abs(at.x - t.centerMap.x) < 1 && Mathf.Abs(at.y - t.centerMap.y) < .35f) continue;
                bool free = true;
                foreach (var slot in t.slotsMap) free &= Mathf.Abs(at.x - slot.x) > BuildingHalf.x * k * 1.2f || Mathf.Abs(at.y - slot.y) > BuildingHalf.y * k * 1.5f;
                if (!free) continue;
                places.Add(at);
                at = MapTurn.In(at);
                var house = art.Place(art.City(i % 2 > 0 ? "ev1" : "ev2"), t.root, at, ModelUnit * K * (.4f + .16f * Roads.Chance(t.province, i + 4)), Order(at.y));
                house.sharedMaterial = material;
                made.Add(house);
            }
            t.villagesMap = places.ToArray();
            return made.ToArray();
        }

        void Draw(Town t, Part p, float now, float unit, float tint)
        {
            float k = Mathf.Clamp01((now - p.born) / Grow), a = t.alpha;
            int order = Order(p.at.y - (p.big ? 40 * t.scale * K : 0));
            bool fresh = k < 1;
            var ruin = p.ruin > 0 && p.key != null ? art.City(p.key + "_y") : null;
            float pop = fresh && p.key != null ? 1 + .1f * Mathf.Sin(k * Mathf.PI) : 1;
            Set(ref p.main, p.key == null || p.ruin >= 1 ? null : art.City(p.key), fresh ? k * a : a, order, Vector2.zero, pop);
            if (ruin) Set(ref p.over, ruin, p.ruin * a, order + 1, Vector2.zero, 1);
            else Set(ref p.over, fresh && p.old != null ? art.City(p.old) : null, (1 - k * k) * a, order - 1, Vector2.zero, 1);
            Set(ref p.crane, p.siteAlpha > 0 ? art.City("insaat") : null, p.siteAlpha * a, order + 2, p.key != null ? new Vector2(22, -20) * (t.scale * K) : Vector2.zero, p.big ? 1 : .62f);
            void Set(ref SpriteRenderer rend, Sprite sprite, float alpha, int at, Vector2 aside, float size)
            {
                if (!sprite)
                {
                    if (rend && rend.enabled) rend.enabled = false;
                    return;
                }
                if (!rend)
                {
                    rend = art.Place(sprite, t.root, p.at + aside, unit, at);
                    rend.sharedMaterial = material;
                    rend.flipX = p.flip;
                }
                if (!rend.enabled) rend.enabled = true;
                if (rend.sprite != sprite) rend.sprite = sprite;
                if (rend.sortingOrder != at) rend.sortingOrder = at;
                var color = new Color(tint, tint, tint, alpha);
                if (rend.color != color) rend.color = color;
                float wide = size * unit;
                if (rend.transform.localScale.x != wide) rend.transform.localScale = Vector3.one * wide;
            }
        }

        // ---- Traffic, planes, tanks ----

        void Drive(Town t, float dt, float dark, float unit, float tint)
        {
            int blocks = 0;
            foreach (var p in t.parts.Values) if (!p.big && p.key != null) blocks++;
            int most = 5 + blocks;
            while (t.cars.Count < most)
            {
                var made = art.Place(carSprite, t.root, t.home, unit * .2f, 0);
                made.sharedMaterial = carMaterial;
                t.cars.Add(new Car { along = Random.value < .5f, lane = Lane(), way = Random.value < .5f ? 1 : -1, at = Random.Range(-2.3f, 2.3f), pace = Random.Range(.32f, .6f), body = made });
                made.color = Paints[Random.Range(0, Paints.Length)];
            }
            foreach (var c in t.cars)
            {
                c.at += c.way * c.pace * dt;
                if (Mathf.Abs(c.at) > 2.4f)
                {
                    c.at = -2.4f * c.way;
                    c.lane = Lane();
                }
                // The road around the town lies at the very edge of its blocks.
                float side = Mathf.Clamp((c.lane + .5f) * Street, -2.32f, 2.32f) + c.way * .045f;
                var v = c.along ? new Vector2(c.at, -side) : new Vector2(side, c.at);
                bool on = t.alpha >= 1 && t.parts.TryGetValue(FirstBlock + (Mathf.RoundToInt(v.x / Street) + 1) * 3 + Mathf.RoundToInt(v.y / Street) + 1, out var block) && block.key != null && block.ruin < .2f;
                if (c.body.enabled != on) c.body.enabled = on;
                if (!on) continue;
                var at = Spot(t, t.home, v);
                var way = c.along ? new Vector2(.8f, -.329f) : new Vector2(.6f, .439f);
                c.body.transform.localPosition = at;
                c.body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                c.body.sortingOrder = Order(at.y) + 1;
                if (dark < .3f) continue;
                float s = t.scale * K;
                Lamp(at + way * (6 * c.way * s), 15 * s, .9f * dark, false);
                Lamp(at - way * (4 * c.way * s), 7 * s, .8f * dark, true);
            }
        }

        /// <summary>One of the two streets through the town or, more often, the road in front of it, where houses hide nobody.</summary>
        static int Lane() => Random.value < .45f ? Random.Range(-1, 1) : 1;

        void Lamp(Vector2 at, float size, float alpha, bool red)
        {
            if (lampsUsed == lamps.Count)
            {
                var made = art.Place(effects.Lamp, root, at, size, BattleEffects.Above - 6);
                made.sharedMaterial = effects.LampMaterial;
                lamps.Add(made);
            }
            var lamp = lamps[lampsUsed++];
            if (!lamp.enabled) lamp.enabled = true;
            lamp.transform.localPosition = at;
            lamp.transform.localScale = Vector3.one * size;
            lamp.color = red ? new Color(1, .22f, .16f, alpha) : new Color(1, .95f, .85f, alpha);
        }

        void Roll(float now)
        {
            for (int i = rolls.Count - 1; i >= 0; i--)
            {
                var r = rolls[i];
                float t = now - r.start;
                bool over = t > RollSeconds + RollGap * (r.jets.Length - 1) || !r.flight.Alive || !r.town.shown;
                for (int j = 0; j < r.jets.Length; j++)
                {
                    if (over)
                    {
                        UnityEngine.Object.Destroy(r.jets[j].gameObject);
                        continue;
                    }
                    float u = (t - j * RollGap) / RollSeconds;
                    r.jets[j].enabled = u > 0;
                    if (u <= 0) continue;
                    var at = Vector2.LerpUnclamped(r.from, r.to, u * u);
                    // It lifts off at the very end.
                    r.jets[j].transform.localPosition = at + new Vector2(0, 6 + Mathf.Max(0, u - .85f) * 60) * K;
                    effects.Glim((Vector2)r.jets[j].transform.localPosition - (r.to - r.from).normalized * (15 * r.town.scale * K), 12 * r.town.scale);
                }
                if (over) rolls.RemoveAt(i);
            }
        }

        void Walk(float now, float dt)
        {
            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                var w = walkers[i];
                float t = now - w.start;
                if (t > WalkSeconds + .9f)
                {
                    UnityEngine.Object.Destroy(w.body.gameObject);
                    walkers.RemoveAt(i);
                    continue;
                }
                var at = Vector2.Lerp(w.from, w.to, t / WalkSeconds);
                w.body.transform.localPosition = at;
                w.body.sortingOrder = Order(at.y - 60 * K);
                w.body.color = new Color(1, 1, 1, Mathf.Clamp01(t * 2) * (1 - Mathf.Clamp01((t - WalkSeconds) / .9f)));
                if (t < WalkSeconds && Random.value < dt * 10) effects.Puff(at - new Vector2(20, 8) * K, 1, .3f);
            }
        }

        void Fly(float now)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                float t = (now - s.start) / ShellSeconds;
                if (t >= 1)
                {
                    UnityEngine.Object.Destroy(s.body.gameObject);
                    shells.RemoveAt(i);
                    Hit(s.town, s.to);
                    continue;
                }
                const float top = 200 * K;
                Vector2 way = s.to.at - s.from, slope = way + new Vector2(0, 4 * top * (1 - 2 * t));
                s.body.transform.localPosition = s.from + way * t + new Vector2(0, 4 * top * t * (1 - t));
                s.body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(slope.y, slope.x) * Mathf.Rad2Deg);
            }
        }

        // ---- "Sanayi ■■□" ----

        static readonly Color Gold = new(.89f, .66f, .18f), Slate = new(.07f, .086f, .094f, .88f), Off = new(.29f, .325f, .34f);

        Tag MakeTag(Vector2 at, string name, int level)
        {
            // In label units, like the names on the map.
            var t = new Tag { at = at, start = Time.unscaledTime, root = new GameObject("Etiket").transform, plates = new SpriteRenderer[2 + Balance.MaxLevel] };
            t.root.SetParent(front, false);
            const float height = 3.3f, box = 1.1f, order = MapDraw.OrderText + 12;
            t.text = MapLabels.Text(name, t.root, 19, new Color(.925f, .918f, .87f));
            t.text.sortingOrder = (int)order + 2;
            float words = t.text.GetPreferredValues().x, wide = words + 8.6f;
            t.text.rectTransform.localPosition = new Vector3(-wide / 2 + 1.4f + words / 2, 0);
            SpriteRenderer Box(float x, float w, float h, Color color, int above)
            {
                var b = art.Place(plate, t.root, new Vector2(x, 0), 1, (int)order + above);
                b.transform.localScale = new Vector3(w, h, 1);
                b.color = color;
                return b;
            }
            t.plates[0] = Box(0, wide, height, Slate, 0);
            t.plates[1] = Box(-wide / 2 + .17f, .34f, height, Gold, 1);
            for (int i = 0; i < Balance.MaxLevel; i++) t.plates[2 + i] = Box(wide / 2 - 5.2f + i * 1.65f, box, box, i < level ? Gold : Off, 1);
            t.root.localPosition = at;
            t.root.localScale = Vector3.zero;
            return t;
        }

        void ShowTags(float now, float zoom)
        {
            for (int i = tags.Count - 1; i >= 0; i--)
            {
                var t = tags[i];
                float k = now - t.start;
                if (k > TagSeconds)
                {
                    UnityEngine.Object.Destroy(t.root.gameObject);
                    tags.RemoveAt(i);
                    continue;
                }
                float alpha = Mathf.Min(1, k * 5) * (1 - Mathf.InverseLerp(2, TagSeconds, k)), scale = zoom * MapLabels.MarkerScale * MapLabels.Grow;
                t.root.localScale = Vector3.one * scale;
                t.root.localPosition = t.at + new Vector2(0, Mathf.InverseLerp(0, .3f, k) * .7f * scale);
                t.text.alpha = alpha;
                for (int j = 0; j < t.plates.Length; j++)
                {
                    var c = j == 0 ? Slate : j == 1 ? Gold : t.plates[j].color;
                    c.a = alpha * (j == 0 ? Slate.a : 1);
                    t.plates[j].color = c;
                }
            }
        }

        /// <summary>A car from above with its shadow, light enough to be painted.</summary>
        static Sprite CarPicture()
        {
            const int w = 32, h = 16;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Araba", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float In(float cy, float half, float r)
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x + .5f - w / 2f) - half), dy = y + .5f - cy;
                        return Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                    }
                    float body = In(9, 7, 4.6f), shade = In(6, 8.5f, 5) * .45f;
                    texture.SetPixel(x, y, new Color(body, body, body, Mathf.Max(body, shade)));
                }
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), w, 0, SpriteMeshType.FullRect);
        }
    }
}
