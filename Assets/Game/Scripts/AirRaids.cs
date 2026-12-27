using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// Flights seen from close up: jets circle along their way, dive on their target, drop bombs, meet air defence and
    /// other planes. The rules have decided the strike before the first bomb falls; a jet goes down only when they took one.
    /// Lengths are in points, like those of <see cref="BattleEffects"/>.
    /// </summary>
    public class AirRaids
    {
        enum Mode { Circle, Fight, Run, Leave }

        class Jet
        {
            public Vector2 at, speed, last;
            /// <summary>Radians, and how far it leans into its turn, -1 to 1.</summary>
            public float head, bank, height, alpha, drop, spin;
            /// <summary>Still growing to its full size after take-off.</summary>
            public bool small;
            public bool falling, placed;
            public Color tint;
            public SpriteRenderer body, shadow;
            /// <summary>Place in the formation, 0 for the leader.</summary>
            public int slot;
        }

        class Raid
        {
            public Flight flight;
            public readonly List<Jet> jets = new(), guards = new();
            public Mode mode;
            /// <summary>Where the formation flies; each jet follows this trace.</summary>
            public Vector2 at;
            public float head, since, born, seen;
            public readonly List<(float time, Vector2 at)> trace = new();
            /// <summary>How far the wingmen keep to the side.</summary>
            public float wide = 120;
            /// <summary>Where the match has the flight.</summary>
            public Vector2 middle, before;
            public float pace;
            public int turn = 1;
            public float radius = Radius;

            // The strike.
            public bool struck, water, fired, dropped;
            public Army target;
            public Vector2 aim, city;
            public int losses, toPlanes, downed, flak;
            public float impact;
            public List<Vector2> way;
            public float gone, length;
        }

        class Bomb
        {
            public Vector2 at, speed;
            public float height, fall;
            public bool water, last;
            public Raid raid;
            public SpriteRenderer body, shadow;
        }

        /// <summary>What is left on the ground.</summary>
        class Mark
        {
            public Vector2 at;
            public SpriteRenderer picture;
            public Color color;
            public float until;
            public bool burns;
        }

        const float K = BattleEffects.Point, Speed = 530, Width = 205, High = 210, Radius = 225, Squeeze = .549f;
        const float FightSeconds = 3.4f, TooFast = 1.2f;
        const int MostRaids = 4, MostMarks = 24;

        readonly GameArt art;
        readonly BattleStages stages;
        readonly BattleEffects effects, ground;
        readonly Missiles missiles;
        readonly Night night;
        readonly Transform root;
        readonly List<Raid> raids = new();
        readonly List<Bomb> bombs = new();
        readonly List<Mark> marks = new();
        readonly List<(Jet jet, Vector2 at, float until)> flares = new();
        readonly List<(float at, Raid raid, Action act)> later = new();
        World world;

        /// <summary>Whether there is land at a point.</summary>
        public Func<Vector2, bool> Land = _ => true;
        /// <summary>Where the units of an army are to be seen.</summary>
        public Func<Army, Unit, Vector2> Spot = (_, _) => Vector2.zero;
        public Func<int, Vector2> Center = _ => Vector2.zero;
        public Func<int, Color> Tint = _ => Color.white;
        public event Action<BattleSound, Vector2> Heard;

        public AirRaids(Transform parent, GameArt art, BattleStages stages, Night night)
        {
            this.art = art;
            this.stages = stages;
            this.night = night;
            ground = stages.Effects;
            root = new GameObject("Canlı hava savaşı").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = MapDraw.OrderText + 17;
            effects = new BattleEffects(root, art, night);
            missiles = new Missiles(root, art, effects, night);
        }

        public void Bind(World match) => world = match;

        static Vector2 Way(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x);
        static Vector2 Left(Vector2 v) => new(-v.y, v.x);

        Raid Of(Flight f)
        {
            foreach (var r in raids) if (r.flight == f) return r;
            return null;
        }

        // ---- What the map asks ----

        public bool Shows(Flight f) => Of(f) != null;

        /// <summary>Whether this flight is shown here instead of by its sign on the map, and where its leader is.</summary>
        public bool Shows(Flight f, out Vector2 leader, out bool striking)
        {
            leader = default;
            striking = false;
            var r = Of(f);
            if (r == null) return false;
            striking = r.struck;
            leader = r.jets.Count > 0 ? r.jets[0].at + new Vector2(0, r.jets[0].height) * K : r.at;
            return true;
        }

        /// <summary>Real seconds until bombs that have been decided on hit this army; 0 when none are on their way.</summary>
        public float ImpactIn(Army a)
        {
            float wait = 0;
            foreach (var r in raids) if (r.struck && r.target == a && r.impact > Time.unscaledTime) wait = Mathf.Max(wait, r.impact - Time.unscaledTime);
            return wait;
        }

        /// <summary>Tells where a flight is; it is shown when it is close to the middle of the screen and slow enough to be followed.</summary>
        /// <param name="goal">Where it is flying to.</param>
        /// <param name="lifting">It has just left a runway that is on the screen.</param>
        public void Follow(Flight f, Vector2 at, Vector2 goal, float zoom, Vector2 eye, bool lifting)
        {
            var r = Of(f);
            if (r == null)
            {
                if (!stages.Near || raids.Count >= MostRaids || (at - eye).magnitude > zoom * 2.2f) return;
                r = Open(f, at, goal, f.Count);
                float left = f.Phase == FlightPhase.Out || f.Target == null ? (float)world.ProgressOf(f) : 1;
                // Fresh from the runway it still has to climb.
                if (left < .03f || lifting) foreach (var j in r.jets) j.height = 10;
                if (lifting)
                {
                    r.head = Cities.RunwayHead;
                    foreach (var j in r.jets) (j.small, j.alpha) = (true, 1);
                }
            }
            float dt = Mathf.Max(Time.unscaledDeltaTime, .001f);
            r.pace = Mathf.Lerp(r.pace, (at - r.before).magnitude / dt, .2f);
            r.before = r.middle = at;
            r.seen = Time.unscaledTime;
            // Too quick to circle: leave it to its sign until it strikes.
            if (r.mode == Mode.Circle && (r.pace > TooFast || (at - eye).magnitude > zoom * 2.8f)) Remove(r);
        }

        Raid Open(Flight f, Vector2 at, Vector2 goal, int count)
        {
            var way = goal - at;
            var r = new Raid { flight = f, at = at, middle = at, before = at, head = way.sqrMagnitude > .001f ? Angle(way) : 0, since = Time.unscaledTime, born = Time.unscaledTime, turn = f.Base % 2 == 0 ? 1 : -1 };
            // Raids in the same air circle at their own distance and against each other.
            foreach (var other in raids)
            {
                if ((other.middle - at).magnitude > Radius * 3 * K || other.radius != r.radius) continue;
                r.radius += 85;
                r.turn = -other.turn;
            }
            for (int i = 0; i < Mathf.Min(3, count); i++) r.jets.Add(Make(Tint(f.Owner), i));
            raids.Add(r);
            return r;
        }

        Jet Make(Color tint, int slot)
        {
            var j = new Jet { slot = slot, height = High, tint = Color.Lerp(tint, Color.white, .8f) };
            j.shadow = art.Stand(art.Jet(0, 0), stages.Root, Vector2.zero, Width * .94f * K, BattleEffects.Above - 3);
            j.body = art.Stand(art.Jet(0, 0), root, Vector2.zero, Width * K, slot);
            return j;
        }

        // ---- The strike ----

        /// <summary>The rules have struck. True when the strike is shown here.</summary>
        /// <param name="from">Where the planes came from.</param>
        public bool Strike(Flight f, Army target, int lost, Vector2 from, float zoom, Vector2 eye)
        {
            var at = new Vector2((float)f.X, (float)f.Y) / 100;
            var r = Of(f);
            if (r == null || r.struck)
            {
                if (r != null) Remove(r);
                if (!stages.Near || raids.Count >= MostRaids || (at - eye).magnitude > zoom * 2.2f) return false;
                // The clock is fast: they come straight from their base.
                r = Open(f, at, at, f.Count + lost);
                var back = (from - at).sqrMagnitude > .01f ? (from - at).normalized : new Vector2(-.6f, .8f);
                r.at = r.middle = r.before = at + back * (1000 * K);
                r.head = Angle(-back);
            }
            r.struck = true;
            r.target = target;
            r.water = target.IsFleet || world.AtSea(target);
            r.aim = Spot(target, Unit.Tank);
            r.city = Center(target.From);
            int shown = r.jets.Count;
            r.losses = lost == 0 ? 0 : f.Count == 0 ? shown : Mathf.Clamp(Mathf.RoundToInt((float)lost * shown / (f.Count + lost)), 1, Mathf.Max(1, shown - 1));
            r.toPlanes = f.LostToPlanes == 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt((float)r.losses * f.LostToPlanes / lost), 1, r.losses);
            r.downed = Mathf.Min(f.Downed, 2);
            r.flak = world.AirDefenceOver(target, f.Owner) > 0 || r.losses > r.toPlanes ? 1 : 0;
            Heard?.Invoke(BattleSound.Jet, r.at);
            if (f.Met > 0) Scramble(r);
            else Dive(r);
            return true;
        }

        /// <summary>Planes of the defender take off and get behind the raid.</summary>
        void Scramble(Raid r)
        {
            Go(r, Mode.Fight);
            r.impact = Time.unscaledTime + FightSeconds + 2.2f;
            int owner = world.OwnerOf(r.target.From), count = Mathf.Min(2, r.flight.Met);
            for (int i = 0; i < count; i++)
            {
                var g = Make(Tint(owner), i + 3);
                g.at = r.city;
                g.height = 8;
                r.guards.Add(g);
            }
            for (int k = 0; k < 3; k++)
                Later(r, 1.55f + k * .32f, () =>
                {
                    var g = r.guards.Find(x => !x.falling);
                    if (g == null) return;
                    for (int i = 0; i < 6; i++)
                        Later(r, i * .045f, () =>
                        {
                            Vector2 way = Way(g.head), nose = Seen(g) + way * (70 * K), side = Left(way);
                            effects.Tracer(nose, nose + way * (Random.Range(300, 360) * K) + side * (Random.Range(-16, 16) * K), true);
                            effects.Flash(nose, 26, .04f);
                        });
                    Heard?.Invoke(BattleSound.Rifle, g.at);
                });
            for (int k = 0; k < r.toPlanes; k++)
                Later(r, 2.2f + k * .35f, () =>
                {
                    Jet g = r.guards.Find(x => !x.falling), prey = Last(r.jets);
                    if (prey == null) return;
                    if (g != null) Hunt(Seen(g) + Way(g.head) * (60 * K), g.head, prey, 430, 0, 6);
                    else Hit(prey);
                });
            if (r.toPlanes == 0) Later(r, 2, () => Flare(r, 4));
            for (int k = 0; k < r.downed; k++)
                Later(r, 1.9f + k * .5f, () =>
                {
                    Jet from = r.jets.Find(x => !x.falling), prey = Last(r.guards);
                    if (prey == null) return;
                    if (from != null) Hunt(Seen(from) + Way(from.head) * (60 * K), from.head + r.turn * .6f, prey, 380, .1f, 7);
                    else Hit(prey);
                });
        }

        /// <summary>A wide turn away from the target and back over it.</summary>
        void Dive(Raid r)
        {
            Go(r, Mode.Run);
            foreach (var g in r.guards) g.slot = -1;
            Vector2 from = r.at, rel = from - r.aim;
            r.way = new List<Vector2>();
            if (rel.magnitude > 700 * K) r.way.Add(from);
            else
            {
                float side = Mathf.Sign(Way(r.head).x * -rel.y + Way(r.head).y * rel.x + .0001f);
                var gate = r.aim + (rel.sqrMagnitude > .01f ? (Vector2)(Quaternion.Euler(0, 0, side * 50) * rel.normalized) : -Way(r.head)) * (470 * K);
                Vector2 a = from + Way(r.head) * (300 * K), b = gate + (gate - r.aim).normalized * (240 * K);
                for (int i = 0; i <= 20; i++)
                {
                    float t = i / 20f, u = 1 - t;
                    r.way.Add(u * u * u * from + 3 * u * u * t * a + 3 * u * t * t * b + t * t * t * gate);
                }
            }
            var last = (r.aim - r.way[^1]).normalized;
            r.way.Add(r.aim);
            r.length = 0;
            for (int i = 1; i < r.way.Count; i++) r.length += (r.way[i] - r.way[i - 1]).magnitude;
            r.way.Add(r.aim + last * (1500 * K));
            r.gone = 0;
            // The second bomb of the leader is the one that counts.
            r.impact = Time.unscaledTime + r.length / (Speed * K) + .34f;
            int falls = Mathf.Min(r.losses - r.toPlanes, Alive(r.jets));
            if (r.flak == 0) return;
            stages.Watch(r.target, Sky(r), false);
            // The missiles have to be there before the bombs are.
            float first = Mathf.Max(0, r.length / (Speed * K) - 1.55f);
            bool all = r.flight.Count == 0;
            for (int k = 0; k < falls; k++)
            {
                int left = k;
                Later(r, all ? Mathf.Max(0, first - .25f) + k * .16f : first + k * .22f, () =>
                {
                    var prey = Last(r.jets, left);
                    if (prey != null) Hunt(Battery(r), Up(r), prey, 260, .1f, 5.5f);
                });
            }
            if (all) return;
            Later(r, first + .1f + falls * .2f, () => Hunt(Battery(r), Up(r), null, 200, .15f, 5));
            Later(r, first + .45f, () => Flare(r, 5));
        }

        Vector2 Battery(Raid r) => stages.Watch(r.target, Sky(r), true) ?? (r.target.Alive ? Spot(r.target, Unit.AirDefence) + new Vector2(0, 50) * K : r.aim + new Vector2(0, 40) * K);
        /// <summary>The way to the raid, along the ground.</summary>
        static float Sky(Raid r) => LiveUnits.Heading(r.at - r.aim);
        static float Up(Raid r) => Mathf.Lerp(Angle(r.at - r.aim), Mathf.PI / 2, .5f);

        void Hunt(Vector2 from, float angle, Jet prey, float speed, float boost, float turn)
        {
            Heard?.Invoke(BattleSound.Tank, from);
            missiles.Launch(from, angle, () =>
            {
                if (prey != null) return prey.body && !prey.falling ? Seen(prey) : null;
                // Fooled by the flares.
                return flares.Count > 0 ? flares[flares.Count / 2].at : null;
            }, at =>
            {
                if (prey is { falling: false } && prey.body && (Seen(prey) - at).magnitude < 160 * K) Hit(prey);
                else
                {
                    effects.Fireball(at, .32f, 6);
                    effects.Flash(at, 90, .2f);
                    effects.Smoke(at, 4, false, 46, 20, 1.6f, .6f);
                }
            }, boost, turn, speed);
        }

        void Flare(Raid r, int count)
        {
            var j = r.jets.Find(x => !x.falling);
            if (j == null) return;
            for (int i = 0; i < count; i++)
                Later(r, i * .09f, () =>
                {
                    if (!j.body || j.falling) return;
                    for (int side = -1; side < 2; side += 2)
                    {
                        var speed = Way(j.head + side * Random.Range(1.7f, 2.1f)) * (125 * K) + j.speed * .25f;
                        effects.Flare(Seen(j), speed);
                        flares.Add((j, Seen(j) + speed * .4f, Time.unscaledTime + 1.1f));
                    }
                });
        }

        void Hit(Jet j)
        {
            if (j.falling || !j.body) return;
            var at = Seen(j);
            effects.Flash(at, 180, .16f);
            effects.Fireball(at, .55f, 12);
            effects.Sparks(at, 16, 260, true);
            effects.Smoke(at, 6, true, 60, 26, 1.8f, .7f);
            j.falling = true;
            j.drop = 30;
            j.spin = Random.value < .5f ? 3 : -3;
            j.speed *= .62f;
            Heard?.Invoke(BattleSound.Blast, j.at);
        }

        static Jet Last(List<Jet> list, int skip = 0)
        {
            for (int i = list.Count - 1; i >= 0; i--) if (!list[i].falling && skip-- <= 0) return list[i];
            return null;
        }

        static int Alive(List<Jet> list)
        {
            int sum = 0;
            foreach (var j in list) if (!j.falling) sum++;
            return sum;
        }

        static Vector2 Seen(Jet j) => j.at + new Vector2(0, j.height * K);

        static void Go(Raid r, Mode mode)
        {
            r.mode = mode;
            r.since = Time.unscaledTime;
        }

        void Later(Raid r, float wait, Action act) => later.Add((Time.unscaledTime + wait, r, act));

        // ---- Every picture ----

        public void Tick(float dt)
        {
            if (root.gameObject.activeSelf != stages.Near)
            {
                root.gameObject.SetActive(stages.Near);
                if (!stages.Near) Clear();
            }
            if (!stages.Near) return;
            float now = Time.unscaledTime;
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (i >= later.Count || later[i].at > now) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                act();
            }
            flares.RemoveAll(f => f.until < now);
            for (int i = raids.Count - 1; i >= 0; i--) Move(raids[i], now, dt);
            Fall(dt);
            missiles.Tick(dt);
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                float left = 1 - Mathf.Clamp01((now - m.until) / 1.5f);
                if (left <= 0)
                {
                    Object.Destroy(m.picture.gameObject);
                    marks.RemoveAt(i);
                    continue;
                }
                if (m.burns) ground.Burn(m.at, dt, left * .8f);
                m.picture.color = new Color(m.color.r, m.color.g, m.color.b, m.color.a * left);
            }
        }

        void Move(Raid r, float now, float dt)
        {
            float speed = Speed * K;
            var f = r.flight;
            bool flying = f.Alive && f.Phase != FlightPhase.Rearming;
            switch (r.mode)
            {
                case Mode.Circle:
                case Mode.Fight:
                    var centre = r.mode == Mode.Fight ? r.aim : r.middle;
                    var rel = r.at - centre;
                    float inward = Mathf.Clamp((rel.magnitude / (r.radius * K) - 1) * 1.3f, -1.2f, 1.5f);
                    float want = Angle(rel) + r.turn * (Mathf.PI / 2 + inward);
                    r.head = Turn(r.head, want, 3.1f * dt);
                    speed = Mathf.Max(speed, r.pace * 1.15f);
                    r.at += Way(r.head) * (speed * dt);
                    if (r.mode == Mode.Fight && now - r.since > FightSeconds) Dive(r);
                    if (r.mode == Mode.Circle && (!flying || now - r.seen > .5f)) Go(r, Mode.Leave);
                    break;
                case Mode.Run:
                    r.gone += speed * dt;
                    var at = Along(r.way, r.gone);
                    if ((at - r.at).sqrMagnitude > 1e-8f) r.head = Angle(at - r.at);
                    r.at = at;
                    if (!r.dropped && r.gone > r.length - 340 * K) Drop(r);
                    if (r.gone < r.length + 330 * K) break;
                    // Home: slow clocks let it be followed on, fast ones have landed it already.
                    r.struck = false;
                    Go(r, flying && r.pace <= TooFast && Alive(r.jets) > 0 ? Mode.Circle : Mode.Leave);
                    break;
                default:
                    r.at += Way(r.head) * (speed * dt);
                    break;
            }
            r.trace.Add((now, r.at));
            while (r.trace.Count > 2 && now - r.trace[1].time > 2) r.trace.RemoveAt(0);

            bool leaves = r.mode == Mode.Leave;
            // They close up for the run, so that the bombs fall together.
            r.wide = Mathf.MoveTowards(r.wide, r.mode == Mode.Run && r.gone < r.length ? 66 : 120, 45 * dt);
            // Planes that are left but not shown take the places of the fallen.
            if (r.mode == Mode.Circle && !r.struck)
            {
                int most = Mathf.Min(3, f.Count);
                for (int slot = 0; slot < most; slot++) if (!r.jets.Exists(j => j.slot == slot)) r.jets.Add(Make(Tint(f.Owner), slot));
                foreach (var j in r.jets) if (j.slot >= most && !j.falling) j.slot = -1;
            }
            for (int i = r.jets.Count - 1; i >= 0; i--)
            {
                var j = r.jets[i];
                if (!j.falling && j.slot >= 0) Form(r, j, j.slot == 0 ? 0 : .3f, j.slot == 0 ? 0 : j.slot == 1 ? r.wide : -r.wide, now, 1);
                if (Fly(j, dt, leaves || j.slot < 0)) continue;
                r.jets.RemoveAt(i);
            }
            for (int i = r.guards.Count - 1; i >= 0; i--)
            {
                var g = r.guards[i];
                if (!g.falling && r.mode == Mode.Fight)
                {
                    float t = now - r.since, close = Mathf.SmoothStep(0, 1, t / 1.5f);
                    Form(r, g, Mathf.Lerp(1.7f, .55f, close) + (g.slot - 3) * .2f, (g.slot - 3) * 70, now, Mathf.SmoothStep(0, 1, t / 1.3f));
                    g.height = Mathf.Lerp(8, High - 10, Mathf.SmoothStep(0, 1, t / 1.2f));
                }
                if (Fly(g, dt, r.mode != Mode.Fight)) continue;
                r.guards.RemoveAt(i);
            }
            if (r.jets.Count == 0 && r.guards.Count == 0 || !flying && r.mode == Mode.Circle && r.jets.Count == 0) Remove(r);
        }

        /// <summary>Puts a jet where the formation was a moment ago, to one side of it.</summary>
        void Form(Raid r, Jet j, float lag, float side, float now, float share)
        {
            Vector2 a = At(r, now - lag), b = At(r, now - lag - .06f), way = a - b;
            if (r.trace.Count < 3 || way.sqrMagnitude < 1e-8f) way = Way(r.head);
            // Before the formation has a trace, the others hang behind it.
            var goal = a + Left(way.normalized) * (side * K) - (now - lag < r.trace[0].time ? way.normalized * ((r.trace[0].time - now + lag) * Speed * K) : Vector2.zero);
            j.last = j.at;
            j.at = !j.placed || share >= 1 ? goal : Vector2.Lerp(j.at, goal, 1 - Mathf.Exp(-16 * share * Time.unscaledDeltaTime));
            if (!j.placed && share < 1) j.at = r.city;
            if (!j.placed) (j.last, j.head) = (j.at, r.head);
            j.placed = true;
        }

        static Vector2 At(Raid r, float time)
        {
            for (int i = r.trace.Count - 1; i > 0; i--)
                if (r.trace[i - 1].time <= time) return Vector2.LerpUnclamped(r.trace[i - 1].at, r.trace[i].at, Mathf.InverseLerp(r.trace[i - 1].time, r.trace[i].time, time));
            return r.trace[0].at;
        }

        static Vector2 Along(List<Vector2> way, float far)
        {
            for (int i = 1; i < way.Count; i++)
            {
                float step = (way[i] - way[i - 1]).magnitude;
                if (far <= step || i == way.Count - 1) return Vector2.LerpUnclamped(way[i - 1], way[i], step > 0 ? far / step : 0);
                far -= step;
            }
            return way[0];
        }

        static float Turn(float from, float to, float most) => Mathf.MoveTowardsAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg, most * Mathf.Rad2Deg) * Mathf.Deg2Rad;

        /// <summary>Moves on and draws one jet; false when it is gone.</summary>
        bool Fly(Jet j, float dt, bool leaves)
        {
            if (j.falling)
            {
                j.drop -= 230 * dt;
                j.height += j.drop * dt;
                j.at += j.speed * dt;
                j.speed *= 1 - .35f * dt;
                j.head += j.spin * dt;
                j.bank = Mathf.Sign(j.spin);
                j.alpha = 1;
                var at = Seen(j);
                effects.Smoke(at, 1, true, 48, 8, 1.9f, .7f);
                if (Random.value < dt * 36) effects.Glim(at + Random.insideUnitCircle * (12 * K), 70);
                effects.Burn(at - new Vector2(0, 14) * K, dt, 1.4f);
                if (j.height <= 0)
                {
                    Crash(j);
                    return false;
                }
            }
            else
            {
                if (leaves || !j.placed) j.at += j.speed * dt;
                else
                {
                    var step = j.at - j.last;
                    if (step.sqrMagnitude > 1e-9f)
                    {
                        float head = Angle(step), turn = Mathf.DeltaAngle(j.head * Mathf.Rad2Deg, head * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt;
                        j.head = Turn(j.head, head, 9 * dt);
                        j.speed = Vector2.Lerp(j.speed, step / dt, .3f);
                        j.bank = Mathf.Lerp(j.bank, Mathf.Clamp(turn * .75f, -1, 1), 1 - Mathf.Exp(-6 * dt));
                    }
                }
                if (leaves) j.bank *= 1 - 3 * dt;
                j.alpha = Mathf.MoveTowards(j.alpha, leaves ? 0 : 1, dt * (leaves ? .9f : 4));
                if (j.slot is >= 0 and < 3) j.height = Mathf.MoveTowards(j.height, High, 170 * dt);
                if (leaves && j.alpha <= 0)
                {
                    Drop(j);
                    return false;
                }
                var tail = Seen(j) - Way(j.head) * (Width * .34f * K * Mathf.Lerp(.75f, 1, Mathf.Abs(Mathf.Cos(j.head))));
                if (j.alpha > .5f) effects.Glim(tail, 26 + Mathf.Sin(Time.unscaledTime * 60) * 4);
                if (Mathf.Abs(j.bank) > .45f && Random.value < dt * 34)
                    for (int s = -1; s < 2; s += 2) effects.Thread(Seen(j) + Vector2.Scale(Left(Way(j.head)), new Vector2(.27f, .17f)) * (s * Width * K), 14, .7f, .3f);
            }
            Draw(j);
            return true;
        }

        static readonly Color Shade = new(0, 0, 0, .3f);

        void Draw(Jet j)
        {
            // The pictures turn in steps of a sixteenth, seen from the south at an angle; the rest is turned in the plane.
            float real = Mathf.Atan2(Mathf.Sin(j.head) / Squeeze, Mathf.Cos(j.head));
            int turn = Mathf.RoundToInt(real / (Mathf.PI / 8));
            float shown = turn * Mathf.PI / 8, rest = Mathf.DeltaAngle(Mathf.Atan2(Squeeze * Mathf.Sin(shown), Mathf.Cos(shown)) * Mathf.Rad2Deg, j.head * Mathf.Rad2Deg);
            turn = (turn % GameArt.JetTurns + GameArt.JetTurns) % GameArt.JetTurns;
            // Leaning to the right of its way is the second row.
            j.body.sprite = art.Jet(turn, j.bank < -.42f ? 1 : j.bank > .42f ? 2 : 0);
            j.body.transform.localPosition = Seen(j);
            j.body.transform.localRotation = Quaternion.Euler(0, 0, rest);
            float burnt = j.falling ? .45f : 1;
            j.body.color = new Color(j.tint.r * burnt, j.tint.g * burnt, j.tint.b * burnt, j.alpha);
            j.shadow.sprite = art.Jet(turn, 0);
            j.shadow.transform.localPosition = j.at + new Vector2(j.height * .32f, -j.height * .06f) * K;
            j.shadow.transform.localRotation = Quaternion.Euler(0, 0, rest);
            j.shadow.color = new Color(Shade.r, Shade.g, Shade.b, Shade.a * j.alpha * Mathf.Clamp(1 - j.height / 520, .35f, 1));
            if (!j.small) return;
            float size = Mathf.Lerp(.3f, 1, Mathf.InverseLerp(10, High, j.height)) * Width * K;
            j.body.transform.localScale = Vector3.one * size;
            j.shadow.transform.localScale = Vector3.one * (size * .94f);
            j.small = j.height < High;
        }

        void Crash(Jet j)
        {
            bool land = Land(j.at);
            ground.Blast(j.at);
            Heard?.Invoke(BattleSound.Blast, j.at);
            stages.Shake(8);
            if (land)
            {
                ground.Hit(j.at - new Vector2(0, 8) * K, 1.2f);
                Scorch(j.at - new Vector2(0, 10) * K, 190);
                var wreck = art.Stand(j.body.sprite, stages.Root, j.at, Width * .8f * K, 0);
                wreck.transform.localRotation = j.body.transform.localRotation;
                wreck.sortingOrder = Mathf.RoundToInt((Width * .1f * K - j.at.y) * 200);
                marks.Add(new Mark { at = j.at, picture = wreck, color = new Color(.17f, .145f, .13f), until = Time.unscaledTime + 12, burns = true });
            }
            else
            {
                ground.Splash(j.at, 1.3f);
                Scorch(j.at, 120);
            }
            ground.After(j.at);
            Drop(j);
        }

        void Scorch(Vector2 at, float size)
        {
            if (marks.Count >= MostMarks) marks[0].until = Mathf.Min(marks[0].until, Time.unscaledTime - 1.5f);
            var burn = art.Stand(ground.Scorch, stages.Root, at, 1, BattleEffects.Below);
            burn.transform.localScale = new Vector3(size * 1.2f, size * .72f, 1) * K;
            marks.Add(new Mark { at = at, picture = burn, color = Color.white, until = Time.unscaledTime + 14 });
        }

        static void Drop(Jet j)
        {
            Object.Destroy(j.body.gameObject);
            Object.Destroy(j.shadow.gameObject);
        }

        // ---- Bombs ----

        void Drop(Raid r)
        {
            r.dropped = true;
            if (r.flight.Count == 0) return;
            foreach (var j in r.jets)
            {
                if (j.falling || j.slot < 0) continue;
                int count = j.slot == 0 ? 4 : 3;
                for (int i = 0; i < count; i++)
                {
                    bool last = j.slot == 0 && i == 1;
                    Later(r, i * .11f + (j.slot == 0 ? 0 : .27f), () =>
                    {
                        if (!j.body || j.falling) return;
                        var b = new Bomb { at = j.at, speed = j.speed * .55f, height = j.height - 14, fall = -40, water = r.water, last = last, raid = r };
                        b.shadow = art.Stand(ground.Dot, stages.Root, b.at, 1, BattleEffects.Above - 2);
                        b.shadow.color = Shade;
                        b.shadow.transform.localScale = new Vector3(20, 8, 1) * K;
                        b.body = art.Stand(ground.Dot, root, b.at, 1, -1);
                        b.body.color = new Color(.24f, .27f, .21f);
                        b.body.transform.localScale = new Vector3(24, 10, 1) * K;
                        bombs.Add(b);
                    });
                }
            }
        }

        void Fall(float dt)
        {
            for (int i = bombs.Count - 1; i >= 0; i--)
            {
                var b = bombs[i];
                b.fall -= 420 * dt;
                b.height += b.fall * dt;
                b.at += b.speed * dt;
                if (b.height > 0)
                {
                    b.body.transform.localPosition = b.at + new Vector2(0, b.height * K);
                    b.body.transform.localRotation = Quaternion.Euler(0, 0, Angle(b.speed / K + new Vector2(0, b.fall * .9f)) * Mathf.Rad2Deg);
                    b.shadow.transform.localPosition = b.at + new Vector2(b.height * .32f * K, 0);
                    continue;
                }
                if (b.water) ground.Splash(b.at, 1.15f);
                else
                {
                    ground.Hit(b.at, 1.5f);
                    Scorch(b.at, 100);
                }
                ground.Flash(b.at, 130, .14f);
                ground.Fireball(b.at + new Vector2(0, 6) * K, .45f, 8);
                stages.Shake(5);
                if (b.last)
                {
                    b.raid.impact = 0;
                    Heard?.Invoke(BattleSound.Blast, b.at);
                }
                Drop(b);
                bombs.RemoveAt(i);
            }
        }

        static void Drop(Bomb b)
        {
            Object.Destroy(b.body.gameObject);
            Object.Destroy(b.shadow.gameObject);
        }

        // ---- Clearing away ----

        void Remove(Raid r)
        {
            foreach (var j in r.jets) Drop(j);
            foreach (var g in r.guards) Drop(g);
            later.RemoveAll(x => x.raid == r);
            raids.Remove(r);
        }

        public void Clear()
        {
            while (raids.Count > 0) Remove(raids[^1]);
            foreach (var b in bombs) Drop(b);
            bombs.Clear();
            foreach (var m in marks) Object.Destroy(m.picture.gameObject);
            marks.Clear();
            flares.Clear();
            missiles.Clear();
            effects.Clear();
        }
    }
}
