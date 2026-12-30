using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>What a battle on stage can be heard doing.</summary>
    public enum BattleSound { Rifle, Tank, Gun, Blast, Jet }

    /// <summary>
    /// Battles seen from close up: a few units of each side face each other and shoot. Who stands there follows the real
    /// armies, and one blows up only when the rules took a unit of its kind. From farther away <see cref="BattleSmoke"/> does.
    /// </summary>
    public class BattleStages
    {
        class Figure
        {
            public int side, slot, country;
            public Unit kind;
            public Vector2 at, goal, way;
            public float size, recoil, next, alpha;
            public int burst;
            public bool leaving, falling;
            /// <summary>The turret stands on the picture of its hull.</summary>
            public SpriteRenderer picture, turret;
            public Color tint = Color.white;
            public bool Fights => !leaving && !falling;

            public bool kneels, running;
            /// <summary>Its place on the ground is <see cref="low"/> points below the middle.</summary>
            public float scale, low, heading, aim, walked, shot = -99, drift;
            public Vector2 home;
            /// <summary>Whom it aims at.</summary>
            public Figure foe;
            /// <summary>Until when air defence looks for planes in this direction.</summary>
            public float watch, planes;
        }

        class Wreck
        {
            public Vector2 at;
            public float since, until;
            public SpriteRenderer picture, turret;
            public Color tint;
            public float low;
            public Unit kind;
            public int country;
            public float heading, aim;
        }

        class Body
        {
            public Vector2 at;
            public float since, heading;
            public int country;
            public SpriteRenderer picture;
        }

        class Stage
        {
            public Battle battle;
            public Vector2 centre;
            public bool mirror, over;
            /// <summary>How the map was turned when it began: it is laid out for that and turns with the ground from then on.</summary>
            public float turn;
            /// <summary>The fight is over, but the winners stay on stage until the flag has changed.</summary>
            public bool hold;
            public readonly List<Army> winners = new();
            /// <summary>The side at the bottom, seen from behind.</summary>
            public int near;
            public float overAt;
            public readonly List<Figure> figures = new();
            public readonly List<Wreck> wrecks = new();
            public readonly List<Body> bodies = new();
            public readonly List<(SpriteRenderer picture, float alpha)> burns = new();
            public readonly Dictionary<Army, (int side, int[] count)> armies = new();
            public readonly int[][] counts = { new int[Balance.UnitCount], new int[Balance.UnitCount] };
            public readonly float[] refill = new float[2], nextLoss = new float[2];
            public int reference;
            public float nextFlare;
            /// <summary>Units whose end the rules have decided, but whose bombs are still falling.</summary>
            public readonly List<(Army army, Figure figure)> doomed = new();
        }

        class Shell
        {
            public Vector2 from, to;
            public float start;
            public Stage stage;
            public SpriteRenderer body, shadow;
        }

        public const float From = 3.6f;
        const float K = BattleEffects.Point, Until = 3.9f, Apart = 2.6f;
        const int MostStages = 3, MostWrecks = 3, MostBurns = 14;
        const float HeavySize = 150, GunSize = 132, FootSize = 62, ShellSeconds = .95f, Aftermath = 12, WreckSeconds = 20, BodySeconds = 7;

        // Places in points around the middle, x right and y up: first the side at the top left, then the one at the bottom right.
        static readonly Vector2[][] Heavy =
        {
            new Vector2[] { new(-195, 112), new(-55, 180), new(-335, 70) },
            new Vector2[] { new(103, -40), new(230, 30), new(230, -118), new(51, -150) }
        };
        static readonly Vector2[][] Foot =
        {
            new Vector2[] { new(-149, 22), new(-263, 38), new(45, 138), new(-215, -12) },
            new Vector2[] { new(-13, -40), new(-49, -118), new(127, 58) }
        };
        static readonly Vector2[] PlateAt = { new(-170, -72), new(125, -238) };

        readonly GameArt art;
        readonly Transform root;
        readonly BattleEffects effects;
        readonly List<Stage> stages = new();
        readonly List<(float at, Stage stage, Action act)> later = new();
        readonly List<Shell> shells = new();
        readonly List<Battle> chosen = new();
        readonly Func<int, Vector2> center;
        readonly Night night;
        double clock;
        float moved, shake;

        /// <summary>True while the flag changes in this province.</summary>
        public Func<int, bool> Held = _ => false;
        /// <summary>Seconds until the bombs of an air raid hit this army; 0 when none are falling.</summary>
        public Func<Army, float> BombsOn = _ => 0;
        /// <summary>How far from the middle of a province its battles are fought, so that the town is not in the way.</summary>
        public Func<int, Vector2> Aside = _ => Vector2.zero;
        public Transform Root => root;
        public BattleEffects Effects => effects;
        /// <summary>Whether the map is close enough for battles on stage.</summary>
        public bool Near => root.gameObject.activeSelf;

        /// <summary>A shot or an explosion at a place on the map.</summary>
        public event Action<BattleSound, Vector2> Heard;

        public BattleStages(Transform parent, GameArt art, Night night, int order, Func<int, Vector2> center)
        {
            this.art = art;
            this.center = center;
            this.night = night;
            root = new GameObject("Canlı savaş").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = order;
            effects = new BattleEffects(root, art, night, true);
        }

        public bool Shows(Battle b)
        {
            foreach (var s in stages) if (s.battle == b && !s.over) return true;
            return false;
        }

        /// <summary>Whether this army is still to be seen on stage, so that its piece has to wait.</summary>
        public bool Holds(Army a)
        {
            foreach (var s in stages) if (s.hold && s.winners.Contains(a)) return true;
            return false;
        }

        static bool Stands(Stage s, Army a) => a.Alive && a.Battle == null && !a.OnRoad && a.From == s.battle.Province;

        /// <summary>Where the plate of an army in a battle on stage belongs, and how many of its side stand before it there.</summary>
        public bool PlateOf(Army a, out Vector2 at, out int before)
        {
            at = default;
            before = 0;
            if (a.Battle == null) return false;
            foreach (var s in stages)
            {
                if (s.battle != a.Battle || s.over || !s.armies.TryGetValue(a, out var known)) continue;
                foreach (var b in a.Battle.Armies)
                {
                    if (b == a) break;
                    if (s.armies.TryGetValue(b, out var other) && other.side == known.side) before++;
                }
                at = s.centre + Turn(s, PlateAt[known.side == s.near ? 1 : 0]) * K;
                float off = Mathf.Abs(Mathf.DeltaAngle(s.turn * Mathf.Rad2Deg, MapTurn.Angle * Mathf.Rad2Deg));
                if (off > 0) at = Vector2.Lerp(at, Under(s, known.side) ?? at, off / 25);
                return true;
            }
            return false;
        }

        /// <summary>Below the lowest of a side as the map is turned now.</summary>
        static Vector2? Under(Stage s, int side)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var f in s.figures)
                if (f.side == side && !f.leaving) (min, max) = (Vector2.Min(min, f.home), Vector2.Max(max, f.home));
            return min.x > max.x ? null : new Vector2((min.x + max.x) / 2, min.y - 100 * K);
        }

        /// <summary>The army whose unit stands under a point, or null; the player's own first.</summary>
        public Army At(Vector2 point, int viewer)
        {
            foreach (var s in stages)
            {
                if (s.over && !s.hold) continue;
                Figure hit = null;
                foreach (var f in s.figures)
                    if (f.Fights && (point - f.at).magnitude < f.size * .4f * K && (hit == null || (point - f.at).sqrMagnitude < (point - hit.at).sqrMagnitude)) hit = f;
                if (hit == null) continue;
                Army best = null;
                if (s.hold) return s.winners.Find(a => a.Owner == viewer) ?? s.winners[0];
                foreach (var pair in s.armies)
                    if (pair.Value.side == hit.side && pair.Key.Alive && (best == null || (pair.Key.Owner == viewer) != (best.Owner == viewer) ? pair.Key.Owner == viewer || best == null : pair.Key.Size > best.Size)) best = pair.Key;
                return best;
            }
            return null;
        }

        /// <summary>Where a unit of this army stands on stage: one that is about to fall, else one of the wanted kind, else any.</summary>
        public Vector2? SpotOf(Army a, Unit kind)
        {
            foreach (var s in stages)
            {
                foreach (var (army, figure) in s.doomed) if (army == a && kind != Unit.AirDefence) return figure.at;
                if (s.over || !s.armies.TryGetValue(a, out var known)) continue;
                Figure best = null;
                foreach (var f in s.figures)
                    if (f.side == known.side && f.Fights && (best == null || f.kind == kind && best.kind != kind)) best = f;
                if (best != null) return best.at;
            }
            return null;
        }

        /// <summary>Planes come from there: the air defence beside this army turns to them.</summary>
        /// <param name="fires">Whether a missile leaves now.</param>
        /// <returns>Where it leaves from, if there is one on stage.</returns>
        public Vector2? Watch(Army a, float planes, bool fires)
        {
            foreach (var s in stages)
            {
                if (s.over || !s.armies.TryGetValue(a, out var known) || s.figures.Find(x => x.side == known.side && x.kind == Unit.AirDefence && x.Fights) is not { } f) continue;
                (f.planes, f.watch) = (planes, Time.unscaledTime + 5);
                if (!fires) return f.at;
                f.aim = planes;
                f.shot = Time.unscaledTime;
                var muzzle = Muzzle(f);
                effects.Flash(muzzle, 60, .12f);
                effects.Smoke(muzzle, 5, false, 40, 20, 1.8f, .55f);
                return muzzle;
            }
            return null;
        }

        /// <summary>Something heavy hits the ground.</summary>
        public void Shake(float points)
        {
            if (Visuals.Shake) shake = Mathf.Max(shake, points);
        }

        /// <summary>From the plan of a stage to where that lies now.</summary>
        static Vector2 Turn(Stage s, Vector2 v)
        {
            if (s.mirror) v.x = -v.x;
            return s.turn == MapTurn.Angle ? v : new Spin(s.turn - MapTurn.Angle).Of(v);
        }

        /// <summary>The map has been turned; the battles stay on their ground.</summary>
        public void Turn(Spin spin)
        {
            foreach (var s in stages)
            {
                s.centre = spin.Of(s.centre);
                foreach (var f in s.figures)
                {
                    (f.at, f.goal, f.home, f.way) = (spin.Of(f.at), spin.Of(f.goal), spin.Of(f.home), spin.Of(f.way));
                    (f.heading, f.aim, f.planes) = (spin.Heading(f.heading), spin.Heading(f.aim), spin.Heading(f.planes));
                }
                foreach (var w in s.wrecks)
                {
                    w.at = spin.Of(w.at);
                    (w.heading, w.aim) = (spin.Heading(w.heading), spin.Heading(w.aim));
                    if (w.turret) Look(w);
                }
                foreach (var b in s.bodies) (b.at, b.heading) = (spin.Of(b.at), spin.Heading(b.heading));
                foreach (var (picture, _) in s.burns) picture.transform.localPosition = spin.Of(picture.transform.localPosition);
            }
            foreach (var x in shells) (x.from, x.to) = (spin.Of(x.from), spin.Of(x.to));
            effects.Turn(spin);
        }

        /// <summary>A burnt tank or launcher as it is seen now, its turret off the ring.</summary>
        void Look(Wreck w)
        {
            bool tank = w.kind == Unit.Tank;
            art.Live(w.picture, tank ? Pose.Hull : Pose.Flak, 0, w.heading, w.country, true);
            art.Live(w.turret, tank ? Pose.Turret : Pose.Launcher, tank ? 0 : 1, w.aim, w.country, true);
            var ring = tank ? Vector2.zero : LiveUnits.FlakRing(w.heading);
            w.turret.transform.localPosition = new Vector3(ring.x - .09f, ring.y + .05f, -.1f);
        }

        public void Tick(World world, Func<Battle, bool> seen, float zoom, Vector2 eye, Func<Army, Vector2> point)
        {
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (world.Time != clock) moved = now;
            clock = world.Time;
            bool close = zoom < (root.gameObject.activeSelf ? Until : From);
            if (root.gameObject.activeSelf != close)
            {
                root.gameObject.SetActive(close);
                if (!close) Clear();
            }
            if (!close) return;
            Choose(world, seen, zoom, eye, point);

            // The guns rest while the clock stands still.
            bool war = now - moved < .3f;
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (later[i].at > now) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                act();
            }
            for (int i = stages.Count - 1; i >= 0; i--)
            {
                var s = stages[i];
                Follow(world, s, now);
                for (int k = s.doomed.Count - 1; k >= 0; k--)
                {
                    var (army, figure) = s.doomed[k];
                    if (BombsOn(army) > 0) continue;
                    s.doomed.RemoveAt(k);
                    Fall(s, figure, 0, true);
                }
                Move(s, now, dt, war);
                if (war && !s.over && now > s.nextFlare)
                    s.nextFlare = now + (night.Launch(s.centre + new Vector2(Random.Range(-110, 60), Random.Range(190, 250)) * K) ? Random.Range(8f, 12f) : 1);
                if (s.over && now > s.overAt + Aftermath + 2) Remove(s);
            }
            Fly(now);
            shake *= Mathf.Exp(-dt * 6);
            root.localPosition = shake > .2f ? Random.insideUnitCircle * (shake * K) : Vector2.zero;
        }

        // ---- Which battles ----

        void Choose(World world, Func<Battle, bool> seen, float zoom, Vector2 eye, Func<Army, Vector2> point)
        {
            chosen.Clear();
            foreach (var s in stages) if (!s.over) chosen.Add(s.battle);
            foreach (var b in world.Battles)
            {
                if (chosen.Count >= MostStages) break;
                if (chosen.Contains(b) || b.Armies.Count < 2 || !seen(b)) continue;
                var at = Middle(b, point);
                if (b.Province >= 0) at += Aside(b.Province);
                if ((at - eye).magnitude > zoom * 2.4f || !OnLand(world, b)) continue;
                bool room = true;
                foreach (var s in stages) room &= s.over || (s.centre - at).magnitude > Apart;
                if (!room) continue;
                Open(world, b, at);
                chosen.Add(b);
            }
            for (int i = stages.Count - 1; i >= 0; i--)
                if ((stages[i].centre - eye).magnitude > zoom * 3.2f || !stages[i].over && world.Battles.Count > 0 && Fighting(world, stages[i].battle) && !seen(stages[i].battle)) Remove(stages[i]);
        }

        static bool Fighting(World world, Battle b)
        {
            foreach (var x in world.Battles) if (x == b) return true;
            return false;
        }

        static bool OnLand(World world, Battle b)
        {
            foreach (var a in b.Armies) if (a.IsFleet || world.AtSea(a)) return false;
            return true;
        }

        static Vector2 Middle(Battle b, Func<Army, Vector2> point)
        {
            var sum = Vector2.zero;
            foreach (var a in b.Armies) sum += point(a);
            return sum / b.Armies.Count;
        }

        void Open(World world, Battle b, Vector2 at)
        {
            // The ground of an earlier battle here is cleared.
            for (int i = stages.Count - 1; i >= 0; i--) if (stages[i].over && (stages[i].centre - at).magnitude < Apart) Remove(stages[i]);
            var home = b.Armies[0];
            foreach (var a in b.Armies) if (!world.IsAttacking(a)) { home = a; break; }
            var s = new Stage { battle = b, centre = at, reference = home.Owner, turn = MapTurn.Angle };
            foreach (var a in b.Armies)
            {
                if (!world.AtWar(a.Owner, home.Owner)) continue;
                // The attackers stand on the side they came from.
                var back = a.OnRoad ? center(a.From) - center(a.To) : center(a.Origin) - center(a.From);
                s.near = back.y <= 0 ? 1 : 0;
                s.mirror = back.x * back.y > 0;
                break;
            }
            // Leaves the name of the city between the two sides.
            s.centre += Turn(s, new Vector2(-45, 20)) * K;
            stages.Add(s);
            Count(world, s);
            for (int side = 0; side < 2; side++) Fill(s, side, true);
        }

        // ---- Following the rules ----

        void Count(World world, Stage s)
        {
            foreach (var c in s.counts) Array.Clear(c, 0, c.Length);
            foreach (var a in s.battle.Armies)
            {
                int side = a.Owner != s.reference && world.AtWar(a.Owner, s.reference) ? 1 : 0;
                if (!s.armies.TryGetValue(a, out var known)) known.count = new int[Balance.UnitCount];
                for (int u = 0; u < Balance.UnitCount; u++) s.counts[side][u] += known.count[u] = a.CountOf((Unit)u);
                s.armies[a] = (side, known.count);
            }
        }

        readonly int[,] lost = new int[2, Balance.UnitCount];
        readonly List<Army> gone = new();

        void Follow(World world, Stage s, float now)
        {
            if (s.over) return;
            Array.Clear(lost, 0, lost.Length);
            bool ends = s.battle.Armies.Count == 0;
            foreach (var pair in s.armies)
            {
                var (side, before) = pair.Value;
                bool here = pair.Key.Battle == s.battle;
                // Whoever marched off alive is not a loss.
                for (int u = 0; u < before.Length; u++)
                    if (pair.Key.Alive) lost[side, u] += before[u] - pair.Key.CountOf((Unit)u);
                    else lost[side, u] += before[u];
                if (!here) gone.Add(pair.Key);
                if (ends && Stands(s, pair.Key)) s.winners.Add(pair.Key);
            }
            Count(world, s);
            for (int side = 0; side < 2; side++)
            {
                bool wiped = Total(s.counts[side]) == 0;
                Army bombed = null;
                float bombs = 0;
                foreach (var pair in s.armies)
                {
                    if (pair.Value.side != side || BombsOn(pair.Key) <= bombs) continue;
                    bombs = BombsOn(pair.Key);
                    bombed = pair.Key;
                }
                for (int u = 0; u < Balance.UnitCount; u++)
                {
                    if (lost[side, u] <= 0) continue;
                    int most = wiped ? 9 : 1;
                    foreach (var f in s.figures)
                    {
                        if (f.side != side || (int)f.kind != u || !f.Fights) continue;
                        if (most-- <= 0 || !wiped && now < s.nextLoss[side]) break;
                        s.nextLoss[side] = now + .35f;
                        s.refill[side] = now + 2.6f + bombs;
                        if (bombs > 0)
                        {
                            f.falling = true;
                            s.doomed.Add((bombed, f));
                        }
                        else Fall(s, f, wiped ? Random.Range(0, .7f) : 0);
                    }
                }
                if (!ends) Fill(s, side, false);
            }
            foreach (var a in gone) s.armies.Remove(a);
            gone.Clear();
            if (!ends) return;
            // The winners turn back into their piece on the map; wrecks and smoke stay for a while.
            s.over = true;
            s.overAt = now;
            s.hold = s.winners.Count > 0 && Held(s.battle.Province);
            if (!s.hold) Release(s);
        }

        static void Release(Stage s)
        {
            s.hold = false;
            foreach (var f in s.figures) if (!f.falling) f.leaving = true;
        }

        static int Total(int[] counts)
        {
            int sum = 0;
            foreach (int c in counts) sum += c;
            return sum;
        }

        readonly int[] wanted = new int[Balance.UnitCount];

        /// <summary>Brings the units on stage in line with the armies.</summary>
        void Fill(Stage s, int side, bool first)
        {
            int place = side == s.near ? 1 : 0, room = Heavy[place].Length;
            var c = s.counts[side];
            Array.Clear(wanted, 0, wanted.Length);
            wanted[(int)Unit.AirDefence] = Mathf.Min(c[(int)Unit.AirDefence], 1);
            room -= wanted[(int)Unit.AirDefence];
            wanted[(int)Unit.Artillery] = Mathf.Min(c[(int)Unit.Artillery], c[(int)Unit.Tank] > 0 ? 1 : room);
            room -= wanted[(int)Unit.Artillery];
            wanted[(int)Unit.Tank] = Mathf.Min(c[(int)Unit.Tank], room);
            wanted[(int)Unit.Infantry] = Mathf.Min(c[(int)Unit.Infantry], Foot[place].Length);
            for (int u = 0; u < wanted.Length; u++)
            {
                int have = 0;
                foreach (var f in s.figures)
                    if (f.side == side && (int)f.kind == u && f.Fights && ++have > wanted[u]) f.leaving = true;
                if (!first && Time.unscaledTime < s.refill[side]) continue;
                for (; have < wanted[u]; have++) if (!Enter(s, side, place, (Unit)u, first)) break;
            }
        }

        bool Enter(Stage s, int side, int place, Unit kind, bool first)
        {
            bool foot = kind == Unit.Infantry;
            var spots = foot ? Foot[place] : Heavy[place];
            int slot = -1;
            // Guns take the places at the back, tanks those in front.
            for (int i = 0; i < spots.Length && slot < 0; i++)
            {
                int k = kind == Unit.Artillery || kind == Unit.AirDefence ? place == 1 ? (i + 2) % spots.Length : spots.Length - 1 - i : i;
                bool free = true;
                foreach (var f in s.figures) free &= f.side != side || f.slot != k || (f.kind == Unit.Infantry) != foot || f.leaving;
                // Nobody drives into a burning wreck; its place is taken once it is gone.
                foreach (var w in s.wrecks) free &= (w.at - s.centre - Turn(s, spots[k]) * K).magnitude > 40 * K;
                if (free) slot = k;
            }
            if (slot < 0) return false;
            bool behind = place == 1, stands = foot && slot % 2 == 1;
            var way = Turn(s, new Vector2(.95f, -.3f)) * (behind ? -1 : 1);
            var at = s.centre + Turn(s, spots[slot]) * K;
            var made = new Figure
            {
                side = side, slot = slot, country = Wearer(s, side, kind, slot), kind = kind, size = foot ? FootSize : kind == Unit.Tank ? HeavySize : GunSize, goal = at, home = at, at = first ? at : at - way * (90 * K), alpha = first ? 1 : 0,
                way = way, next = Random.Range(.3f, 1.8f), kneels = !stands, drift = Time.unscaledTime + Random.Range(2f, 6f)
            };
            (made.scale, made.low) = kind switch
            {
                Unit.Tank => (LiveUnits.TankScale, LiveUnits.TankLow), Unit.Infantry => (LiveUnits.ManScale, LiveUnits.ManLow),
                Unit.Artillery => (LiveUnits.GunScale, LiveUnits.GunLow), _ => (LiveUnits.FlakScale, LiveUnits.FlakLow)
            };
            made.heading = made.aim = LiveUnits.Heading(way);
            made.picture = art.Stand(null, root, made.at, made.scale * K, 0);
            if (kind is Unit.Tank or Unit.AirDefence)
            {
                made.turret = art.Stand(null, made.picture.transform, Vector2.zero, 1, 0);
                made.turret.transform.localPosition = new Vector3(0, 0, -.1f);
            }
            s.figures.Add(made);
            return true;
        }

        /// <summary>Whose uniform the next one wears: allies on one side take turns.</summary>
        static int Wearer(Stage s, int side, Unit kind, int slot)
        {
            int owners = 0;
            foreach (var x in s.armies) if (x.Value.side == side && x.Value.count[(int)kind] > 0) owners++;
            int turn = owners > 0 ? slot % owners : 0;
            foreach (var x in s.armies) if (x.Value.side == side && x.Value.count[(int)kind] > 0 && turn-- == 0) return x.Key.Owner;
            return s.reference;
        }

        static Vector2 Muzzle(Figure f)
        {
            var end = f.kind == Unit.Tank ? LiveUnits.TankMuzzle(f.aim) : f.kind == Unit.Infantry ? LiveUnits.ManMuzzle(f.heading, f.kneels) : f.kind == Unit.Artillery ? LiveUnits.GunMuzzle(f.heading) : LiveUnits.FlakMuzzle(f.heading, f.aim);
            return f.at + (end * f.scale - new Vector2(0, f.low)) * K;
        }

        /// <summary>Drives and runs, turns to the enemy, and shows the right picture; true when it is ready to shoot.</summary>
        bool Live(Stage s, Figure f, float now, float dt, bool war)
        {
            bool foot = f.kind == Unit.Infantry, tank = f.kind == Unit.Tank, flak = f.kind == Unit.AirDefence;
            if (f.foe is not { Fights: true }) f.foe = war && !flak && !s.over && f.Fights ? Any(s, 1 - f.side) : null;
            float to = f.foe != null ? LiveUnits.Heading(f.foe.at - f.at) : f.heading;
            var way = f.goal - f.at;
            bool moves = way.sqrMagnitude > 1e-6f;
            if (moves)
            {
                float course = LiveUnits.Heading(way), off = LiveUnits.Between(f.heading, course);
                // A tank backs up rather than show its rear.
                if (tank && Mathf.Abs(off) > 1.75f) off = LiveUnits.Between(f.heading, course += Mathf.PI);
                f.heading = LiveUnits.Turn(f.heading, course, (foot ? 9 : 1.3f) * dt);
                float step = (foot ? 82 : 45 * Mathf.Clamp01(1.2f - Mathf.Abs(off) * 1.4f)) * K * dt;
                f.at = Vector2.MoveTowards(f.at, f.goal, step);
                f.walked += step / K;
                if (tank && Random.value < dt * 7) effects.Dust(f.at - (LiveUnits.At(f.heading, 1.1f) * f.scale + new Vector2(0, f.low)) * K, 1, 26);
            }
            else if (war && !s.over && f.Fights && now > f.drift)
            {
                // Nobody stays in the enemy's sights for long.
                f.drift = now + (foot ? Random.Range(3f, 6.5f) : Random.Range(4.5f, 9f));
                if (foot)
                {
                    f.goal = f.home + new Vector2(Random.Range(-34, 34), Random.Range(-16, 16)) * K;
                    f.kneels = Random.value < .6f;
                }
                else if (tank) f.goal = f.home + (f.way * Random.Range(-26, 30) + new Vector2(0, Random.Range(-7, 7))) * K;
            }
            f.running = foot && moves;
            if (tank) f.aim = LiveUnits.Turn(f.aim, f.foe != null ? to : f.heading, 1.7f * dt);
            else if (!moves && f.foe != null) f.heading = LiveUnits.Turn(f.heading, to, (foot ? 6 : .5f) * dt);
            // The radar searches the sky until planes come.
            if (flak) f.aim = LiveUnits.Turn(f.aim, now < f.watch ? f.planes : f.heading + Mathf.Sin(now * .4f + f.slot) * .9f, (now < f.watch ? 3 : .8f) * dt);

            float since = now - f.shot;
            if (tank)
            {
                art.Live(f.picture, Pose.Hull, 0, f.heading, f.country, true);
                art.Live(f.turret, Pose.Turret, since < .2f ? 1 : 0, f.aim, f.country, true);
            }
            else if (f.running) art.Live(f.picture, Pose.Run, (int)(f.walked / (LiveUnits.Stride * f.scale) * 8) % 8, f.heading, f.country, true);
            else if (foot) art.Live(f.picture, f.kneels ? Pose.Kneel : Pose.Stand, since < .05f ? 1 : 0, f.heading, f.country, true);
            else if (flak)
            {
                art.Live(f.picture, Pose.Flak, 0, f.heading, f.country, true);
                art.Live(f.turret, Pose.Launcher, since < 6 ? 1 : 0, f.aim, f.country, true);
                var ring = LiveUnits.FlakRing(f.heading);
                f.turret.transform.localPosition = new Vector3(ring.x, ring.y, -.1f);
            }
            else art.Live(f.picture, Pose.Gun, LiveUnits.Crew(since, f.next), f.heading, f.country, true);
            // The whole tank gives way a little.
            var kick = tank ? LiveUnits.At(f.aim, f.recoil * 4) : Vector2.zero;
            Draw(f.picture, f.at, f.size, f.alpha, Color.white, f.turret, kick + new Vector2(0, f.low));
            return !f.running && f.foe != null && (foot || Mathf.Abs(LiveUnits.Between(tank ? f.aim : f.heading, to)) < (tank ? .06f : .6f));
        }

        /// <summary>The enemy hits this one for good.</summary>
        void Fall(Stage s, Figure f, float wait, bool bombed = false)
        {
            f.falling = true;
            Figure by = null;
            foreach (var x in s.figures) if (x.side != f.side && x.Fights && x.kind != Unit.AirDefence && (by == null || x.kind == Unit.Tank && by.kind != Unit.Tank)) by = x;
            if (by != null && !bombed && f.kind != Unit.Infantry) Later(s, wait, () =>
            {
                if (!by.picture) return;
                (by.foe, by.aim) = (f, LiveUnits.Heading(f.at - by.at));
                Shoot(by, f, false);
            });
            Later(s, wait + .1f, () =>
            {
                if (!f.picture) return;
                s.figures.Remove(f);
                if (f.kind == Unit.Infantry)
                {
                    effects.Dust(f.at - new Vector2(0, 20) * K, 5, 30);
                    if (bombed) effects.Smoke(f.at - new Vector2(0, 10) * K, 5, false, 60, 18, 1.8f, .7f);
                    s.bodies.Add(new Body { at = f.at, since = Time.unscaledTime, heading = f.heading, country = f.country, picture = f.picture });
                    return;
                }
                effects.Blast(f.at + new Vector2(0, 8) * K);
                Later(s, .42f, () => effects.After(f.at));
                Scorch(s, f.at - new Vector2(0, 12) * K, 190, 1);
                shake = 9;
                Heard?.Invoke(BattleSound.Blast, f.at);
                var tint = new Color(.31f, .27f, .24f);
                if (f.kind == Unit.Artillery)
                {
                    // The crew is gone.
                    bool back = LiveUnits.At(f.heading, 1).y > 0;
                    art.Undress(f.picture, true);
                    f.picture.sprite = art.Of(back ? Icon.ArtilleryBack : Icon.Artillery);
                    f.picture.flipX = Mathf.Cos(f.heading) > 0 == back;
                    f.picture.transform.localScale = Vector3.one * (f.size * 1.05f * K);
                    f.low = 0;
                }
                // The blast throws the turret off its ring.
                else if (f.turret) f.aim += Random.Range(.3f, .6f);
                if (s.wrecks.Count >= MostWrecks) s.wrecks[0].until = Mathf.Min(s.wrecks[0].until, Time.unscaledTime);
                var wreck = new Wreck { at = f.at, since = Time.unscaledTime, until = Time.unscaledTime + WreckSeconds, picture = f.picture, turret = f.turret, tint = tint, low = f.low, kind = f.kind, country = f.country, heading = f.heading, aim = f.aim };
                if (wreck.turret) Look(wreck);
                s.wrecks.Add(wreck);
            });
        }

        void Later(Stage s, float wait, Action act) => later.Add((Time.unscaledTime + wait, s, act));

        // ---- Movement and fire ----

        void Move(Stage s, float now, float dt, bool war)
        {
            if (s.hold && (!Held(s.battle.Province) || !s.winners.Exists(a => Stands(s, a)))) Release(s);
            for (int i = s.figures.Count - 1; i >= 0; i--)
            {
                var f = s.figures[i];
                f.alpha = Mathf.MoveTowards(f.alpha, f.leaving ? 0 : 1, dt * 2.2f);
                if (f.leaving && f.alpha <= 0)
                {
                    Object.Destroy(f.picture.gameObject);
                    s.figures.RemoveAt(i);
                    continue;
                }
                f.recoil *= Mathf.Exp(-dt * 9);
                bool ready = Live(s, f, now, dt, war);
                if (!war || s.over || !f.Fights) continue;
                f.next -= dt;
                // A gun is loaded only while it can see somebody.
                if (f.next > 0 || !ready) continue;
                f.shot = now;
                Act(s, f, f.foe);
                if (f.burst == 0 && Random.value < .5f) f.foe = null;
            }
            for (int i = s.wrecks.Count - 1; i >= 0; i--)
            {
                var w = s.wrecks[i];
                if (s.over) w.until = Mathf.Min(w.until, s.overAt + Aftermath);
                float left = 1 - Mathf.Clamp01((now - w.until) / 1.5f);
                if (left <= 0)
                {
                    Object.Destroy(w.picture.gameObject);
                    s.wrecks.RemoveAt(i);
                    continue;
                }
                Draw(w.picture, w.at, HeavySize, left, w.tint, w.turret, new Vector2(0, w.low));
                effects.Burn(w.at, dt, left * Mathf.Lerp(1, .35f, (now - w.since) / 14));
            }
            for (int i = s.bodies.Count - 1; i >= 0; i--)
            {
                var b = s.bodies[i];
                float since = now - b.since, left = 1 - Mathf.Clamp01((since - BodySeconds) / 1.5f);
                if (left <= 0)
                {
                    Object.Destroy(b.picture.gameObject);
                    s.bodies.RemoveAt(i);
                    continue;
                }
                art.Live(b.picture, Pose.Fall, (int)(since / .13f), b.heading, b.country, true);
                // Whoever is on his feet covers those who lie.
                Draw(b.picture, b.at, -FootSize, left, Color.white, null, new Vector2(0, LiveUnits.ManLow));
            }
            float fade = s.over ? 1 - Mathf.Clamp01((now - s.overAt - Aftermath) / 1.5f) : 1;
            if (fade < 1) foreach (var (picture, alpha) in s.burns) picture.color = new Color(1, 1, 1, alpha * fade);
        }

        /// <param name="off">Points from the picture's own place back to the middle of the unit.</param>
        static void Draw(SpriteRenderer picture, Vector2 at, float size, float alpha, Color tint, SpriteRenderer turret = null, Vector2 off = default)
        {
            picture.transform.localPosition = at - off * K;
            // Whoever stands lower on the screen covers those behind.
            picture.sortingOrder = Mathf.RoundToInt((size * .2f * K - at.y) * 200);
            tint.a = alpha;
            picture.color = tint;
            if (!turret) return;
            turret.sortingOrder = picture.sortingOrder;
            turret.color = tint;
        }

        static Figure Any(Stage s, int side)
        {
            Figure pick = null;
            int seen = 0;
            foreach (var f in s.figures) if (f.side == side && f.Fights && Random.Range(0, ++seen) == 0) pick = f;
            return pick;
        }

        void Act(Stage s, Figure f, Figure enemy)
        {
            var muzzle = Muzzle(f);
            switch (f.kind)
            {
                case Unit.Tank:
                    f.next = Random.Range(2f, 3.2f);
                    Shoot(f, enemy, true, s);
                    break;
                case Unit.Artillery:
                    f.next = Random.Range(2.8f, 3.8f);
                    f.recoil = 1.3f;
                    effects.Flash(muzzle, 110, .12f);
                    effects.Smoke(muzzle, 6, false, 46, 26, 1.6f, .55f);
                    Heard?.Invoke(BattleSound.Gun, f.at);
                    var to = enemy.at + new Vector2(Random.Range(-80, 80), Random.Range(-60, -20)) * K;
                    var shell = new Shell { stage = s, from = muzzle, to = to, start = Time.unscaledTime };
                    shell.shadow = art.Stand(effects.Dot, root, muzzle, 14 * K, BattleEffects.Below + 1);
                    shell.shadow.color = new Color(0, 0, 0, .35f);
                    shell.shadow.transform.localScale = new Vector3(14, 6, 1) * K;
                    shell.body = art.Stand(effects.Dot, root, muzzle, 9 * K, BattleEffects.Above - 1);
                    shell.body.color = new Color(.11f, .1f, .09f);
                    shells.Add(shell);
                    break;
                case Unit.Infantry:
                    if (f.burst == 0)
                    {
                        f.burst = 5;
                        Heard?.Invoke(BattleSound.Rifle, f.at);
                    }
                    f.burst--;
                    f.next = f.burst > 0 ? .09f : Random.Range(.9f, 2.2f);
                    f.recoil = .35f;
                    effects.Flash(muzzle, 30, .05f);
                    var hit = enemy.at + new Vector2(Random.Range(-30, 30), Random.Range(-24, 10)) * K;
                    effects.Tracer(muzzle, hit, true);
                    if (f.burst == 0) effects.Dust(hit - new Vector2(0, 12) * K, 2, 20);
                    break;
            }
        }

        /// <summary>A tank fires; its shell strikes near the enemy unless this is the shot that ends it.</summary>
        void Shoot(Figure f, Figure enemy, bool lands, Stage s = null)
        {
            var muzzle = Muzzle(f);
            var ahead = LiveUnits.At(f.aim, 1);
            f.recoil = 1;
            f.shot = Time.unscaledTime;
            night.Shine(f.at, 520, .22f, .9f);
            effects.Flash(muzzle, f.size * .62f);
            effects.Flash(muzzle + ahead * (20 * K), f.size * .4f, .08f);
            effects.Smoke(muzzle, 4, false, 34, 20, 1.2f, .5f);
            effects.Dust(f.at - new Vector2(0, f.size * .2f) * K, 3, 34);
            Heard?.Invoke(BattleSound.Tank, f.at);
            var aim = enemy.at + new Vector2(Random.Range(-14, 14), 6) * K;
            effects.Tracer(muzzle, aim, false);
            if (!lands) return;
            Later(s, .1f, () =>
            {
                if (Random.value < .45f)
                {
                    effects.Flash(aim, 60);
                    effects.Sparks(aim, 16, 220);
                    effects.Smoke(aim, 2, false, 40, 14, 1.2f, .5f);
                    return;
                }
                var miss = enemy.at + new Vector2(Random.Range(-75, 75), Random.Range(-58, -30)) * K;
                effects.Hit(miss, .8f);
                Scorch(s, miss, 56, .9f);
            });
        }

        void Fly(float now)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                float t = (now - s.start) / ShellSeconds;
                if (t < 1)
                {
                    var ground = Vector2.Lerp(s.from, s.to, t);
                    s.body.transform.localPosition = ground + new Vector2(0, Mathf.Sin(t * Mathf.PI) * 170 * K);
                    s.shadow.transform.localPosition = ground - new Vector2(0, 30 * (1 - t) * K);
                    continue;
                }
                effects.Hit(s.to, 1.25f);
                night.Shine(s.to, 700, .4f, .9f);
                Scorch(s.stage, s.to, 88, .9f);
                shake = Mathf.Max(shake, 3);
                Drop(i);
            }
        }

        void Drop(int i)
        {
            Object.Destroy(shells[i].body.gameObject);
            Object.Destroy(shells[i].shadow.gameObject);
            shells.RemoveAt(i);
        }

        void Scorch(Stage s, Vector2 at, float size, float alpha)
        {
            if (s.burns.Count >= MostBurns)
            {
                Object.Destroy(s.burns[0].picture.gameObject);
                s.burns.RemoveAt(0);
            }
            var burn = art.Stand(effects.Scorch, root, at, 1, BattleEffects.Below);
            burn.transform.localScale = new Vector3(size * 1.2f, size * .72f, 1) * K;
            burn.color = new Color(1, 1, 1, alpha);
            s.burns.Add((burn, alpha));
        }

        // ---- Clearing away ----

        void Remove(Stage s)
        {
            foreach (var f in s.figures) Object.Destroy(f.picture.gameObject);
            foreach (var w in s.wrecks) Object.Destroy(w.picture.gameObject);
            foreach (var b in s.bodies) Object.Destroy(b.picture.gameObject);
            foreach (var (picture, _) in s.burns) Object.Destroy(picture.gameObject);
            for (int i = shells.Count - 1; i >= 0; i--) if (shells[i].stage == s) Drop(i);
            later.RemoveAll(x => x.stage == s);
            stages.Remove(s);
        }

        void Clear()
        {
            while (stages.Count > 0) Remove(stages[^1]);
            effects.Clear();
            shake = 0;
        }
    }
}
