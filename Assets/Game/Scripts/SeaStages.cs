using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// Fights at sea from close up. Fleets within range of an enemy, and the transports they hunt, are drawn as ships that
    /// face each other and fire; one sinks only when the rules took a ship. Lengths are in points, as in <see cref="BattleEffects"/>.
    /// </summary>
    public class SeaStages
    {
        class Ship
        {
            public int slot;
            public Vector2 at, place;
            public float alpha, next, phase, sunkAt;
            /// <summary>Where it steams, and on which side its guns are.</summary>
            public float heading;
            public int side;
            public bool doomed, sunk, leaving;
            public SpriteRenderer picture, oil;
            public Material cut;
            public bool Fights => !sunk && !leaving;
        }

        class Squadron
        {
            public Army army;
            public bool transport, back, mirror, over, dead;
            public Vector2 centre, facing, plate;
            public float course;
            public Army foe;
            public float fought, refill, check;
            public int known;
            public readonly List<Ship> ships = new();
            public readonly List<Ship> bombed = new();
        }

        class Shell
        {
            public Vector2 from, to;
            public float start;
            public Squadron by, on;
            public Ship target;
            public bool hits;
            public SpriteRenderer body, shadow;
        }

        const float K = BattleEffects.Point, Width = 230, Apart = 490, ShellSeconds = 1.05f, ShellTop = 190, SinkSeconds = 6.8f, Linger = 4;
        const int MostSquadrons = 6;

        /// <summary>Places in the formation for ships seen from the front and from behind, x right and y up.</summary>
        static readonly Vector2[] Front = { new(133, 100), new(-157, 18), new(23, -122) }, Back = { new(-163, -10), new(57, 105), new(117, -90) };
        static readonly float[] Closer = { 1, .75f, .5f, .3f, 0 };

        /// <summary>Of one picture, as shares of its size from the top left: the bow and stern guns, the launcher, and where the water cuts the hull at the left edge and how much lower it does at the right.</summary>
        readonly struct Look
        {
            public readonly Vector2 bow, stern, launcher;
            public readonly float line, slope;
            public Look(Vector2 bow, Vector2 stern, Vector2 launcher, float line, float slope) => (this.bow, this.stern, this.launcher, this.line, this.slope) = (bow, stern, launcher, line, slope);
        }

        static readonly Look WarshipFront = new(new(.855f, .565f), new(.125f, .373f), new(.665f, .57f), .545f, .21f),
            WarshipBack = new(new(.147f, .373f), new(.87f, .565f), new(.303f, .475f), .486f, .316f),
            ShipFront = new(new(.8f, .5f), new(.2f, .4f), new(.5f, .5f), .545f, .254f), ShipBack = new(new(.2f, .4f), new(.8f, .5f), new(.5f, .5f), .483f, .262f);

        readonly GameArt art;
        readonly BattleStages stages;
        readonly BattleEffects effects;
        readonly Missiles missiles;
        readonly Transform root;
        readonly List<Squadron> squadrons = new();
        readonly List<Shell> shells = new();
        readonly List<(float at, Squadron squadron, Action act)> later = new();
        readonly Dictionary<Army, Army> foes = new();
        float nextLook, moved;
        double clock;
        World world;

        public Func<Vector2, bool> Land = _ => false;
        public Func<Army, Vector2> Point = _ => Vector2.zero;
        public Func<Army, float> BombsOn = _ => 0;
        public event Action<BattleSound, Vector2> Heard;

        public SeaStages(GameArt art, BattleStages stages, Night night)
        {
            this.art = art;
            this.stages = stages;
            root = stages.Root;
            effects = stages.Effects;
            missiles = new Missiles(root, art, effects, night);
        }

        public void Bind(World match)
        {
            world = match;
            world.Shelled += OnShelled;
            // Fleets that join are not lost.
            world.ArmyMerged += (gone, _) => { if (Of(gone) is { } s) Remove(s); };
        }

        Squadron Of(Army a)
        {
            foreach (var s in squadrons) if (s.army == a) return s;
            return null;
        }

        // ---- What the map asks ----

        public bool Shows(Army a) => Of(a) is { over: false };

        public bool PlateOf(Army a, out Vector2 at)
        {
            at = default;
            if (Of(a) is not { over: false } s) return false;
            at = s.plate;
            return true;
        }

        public Vector2? SpotOf(Army a)
        {
            if (Of(a) is not { } s) return null;
            if (s.bombed.Count > 0) return s.bombed[0].at;
            var ship = s.ships.Find(x => x.Fights);
            return ship?.at;
        }

        public Army At(Vector2 point)
        {
            foreach (var s in squadrons)
                if (!s.over && s.army.Alive)
                    foreach (var ship in s.ships) if (ship.Fights && (point - ship.at).magnitude < Width * .38f * K) return s.army;
            return null;
        }

        static Vector2 Turn(Squadron s, Vector2 v) => s.mirror ? new Vector2(-v.x, v.y) : v;
        static Look LookOf(Squadron s) => s.transport ? s.back ? ShipBack : ShipFront : s.back ? WarshipBack : WarshipFront;
        /// <summary>A place on a warship, from the middle of the ship.</summary>
        static Vector2 On(Ship ship, Vector2 place) => ship.at + (place * LiveUnits.ShipScale - new Vector2(0, LiveUnits.ShipLow)) * K;
        static Vector2 Launcher(Squadron s, Ship ship) => s.transport ? Place(s, ship, LookOf(s).launcher) : On(ship, LiveUnits.At(ship.heading, .95f, .7f));
        static Vector2 Gatling(Squadron s, Ship ship) => s.transport ? Place(s, ship, LookOf(s).stern) : On(ship, LiveUnits.At(ship.heading, -1.1f, .95f));
        static Vector2 Place(Squadron s, Ship ship, Vector2 share) => ship.at + Turn(s, new Vector2(share.x - .5f, .5f - share.y)) * (Width * K);

        // ---- Following the rules ----

        public void Tick(Func<Army, bool> seen, float zoom, Vector2 eye, float dt)
        {
            if (!stages.Near)
            {
                if (squadrons.Count > 0) Clear();
                return;
            }
            float now = Time.unscaledTime;
            if (world.Time != clock) moved = now;
            clock = world.Time;
            bool war = now - moved < .3f;
            if (now >= nextLook)
            {
                nextLook = now + .25f;
                Match(seen, zoom, eye, now);
            }
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (i >= later.Count || later[i].at > now) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                act();
            }
            for (int i = squadrons.Count - 1; i >= 0; i--) Move(squadrons[i], now, dt, war);
            Fly(now);
            missiles.Tick(dt);
        }

        /// <summary>Who fights whom right now.</summary>
        void Match(Func<Army, bool> seen, float zoom, Vector2 eye, float now)
        {
            foes.Clear();
            foreach (var f in world.Fleets)
            {
                if (!seen(f) || (Point(f) - eye).magnitude > zoom * 2.6f) continue;
                var t = world.FleetTarget(f);
                if (t == null || !t.IsFleet && !world.Afloat(t) || !seen(t)) continue;
                foes[f] = t;
                if (!foes.ContainsKey(t)) foes[t] = f;
            }
            foreach (var pair in foes)
            {
                var s = Of(pair.Key);
                if (s == null)
                {
                    if (squadrons.Count >= MostSquadrons) continue;
                    s = Open(pair.Key, pair.Value);
                }
                s.foe = pair.Value;
                s.fought = now;
                s.over = false;
            }
            for (int i = squadrons.Count - 1; i >= 0; i--)
                if ((squadrons[i].centre - eye).magnitude > zoom * 3.4f || squadrons[i].army.Alive && !seen(squadrons[i].army)) Remove(squadrons[i]);
        }

        Squadron Open(Army a, Army foe)
        {
            var s = new Squadron { army = a, foe = foe, transport = !a.IsFleet, known = a.Size };
            var way = Point(foe) - Point(a);
            if (way.magnitude < .05f) way = a.Id < foe.Id ? new Vector2(1, -.3f) : new Vector2(-1, .3f);
            s.back = way.y > 0;
            s.mirror = way.x > 0 == s.back;
            s.facing = Turn(s, new Vector2(.95f, -.3f) * (s.back ? -1 : 1));
            if (!s.transport) Steer(s, way);
            s.centre = Middle(s);
            squadrons.Add(s);
            for (int i = 0; i < Shown(s); i++) Enter(s, true);
            s.plate = Below(s);
            return s;
        }

        /// <summary>Warships lay a course that brings all their guns to bear.</summary>
        static void Steer(Squadron s, Vector2 way)
        {
            float to = LiveUnits.Heading(way), best = -1;
            for (int i = 0; i < 4; i++)
            {
                float course = (i < 2 ? 1 : -1) * (i % 2 == 0 ? .84f : Mathf.PI - .84f), off = LiveUnits.Between(course, to), good = Mathf.Abs(Mathf.Sin(off)) - (Mathf.Cos(off) < -.2f ? .6f : 0);
                if (good <= best) continue;
                best = good;
                s.course = course;
            }
            s.facing = LiveUnits.At(s.course, 1).normalized;
        }

        /// <summary>Under the lowest of its ships.</summary>
        static Vector2 Below(Squadron s)
        {
            float x = 0, y = float.MaxValue;
            int count = 0;
            foreach (var ship in s.ships)
            {
                if (ship.leaving) continue;
                x += ship.at.x;
                y = Mathf.Min(y, ship.at.y);
                count++;
            }
            return count > 0 ? new Vector2(x / count, y - 88 * K) : s.centre;
        }

        /// <summary>Two fleets in the same water move apart so that both can be seen, but never ashore.</summary>
        Vector2 Middle(Squadron s)
        {
            Vector2 at = Point(s.army);
            if (s.foe == null || !s.foe.Alive) return s.centre == Vector2.zero ? at : s.centre;
            var way = Point(s.foe) - at;
            float push = Mathf.Max(0, Apart * K - way.magnitude) / 2;
            var back = way.magnitude > .05f ? -way.normalized : -s.facing;
            foreach (float k in Closer) if (k == 0 || !Land(at + back * (push * k))) return at + back * (push * k);
            return at;
        }

        static int Shown(Squadron s) => !s.army.Alive ? 0 : s.transport ? Mathf.Min(2, (s.army.Size + 7) / 8) : Mathf.Min(3, s.army.Size);

        bool Afloat(Squadron s, Vector2 at)
        {
            var hull = s.facing * (Width * .37f * K);
            var low = new Vector2(0, Width * .17f * K);
            return !Land(at) && !Land(at + hull) && !Land(at - hull) && !Land(at - low) && !Land(at + hull - low) && !Land(at - hull - low);
        }

        /// <summary>A place in the formation that lies on water and is free, as far from the middle as it should be or closer.</summary>
        bool Find(Squadron s, int slot, Ship self, out Vector2 place)
        {
            foreach (float k in Closer)
                if (Free(s, place = Turn(s, (s.back ? Back : Front)[slot]) * (K * k), self)) return true;
            // Close to a coast: wherever there is water nearby.
            for (int far = 120; far <= 420; far += 75)
                for (int i = 0; i < 16; i++)
                {
                    float angle = (i % 2 == 0 ? i : -i - 1) * Mathf.PI / 16 + Mathf.PI / 2;
                    if (Free(s, place = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .8f) * (far * K), self)) return true;
                }
            place = Vector2.zero;
            return s.ships.Count == 0 || s.ships.Count == 1 && s.ships[0] == self;
        }

        bool Free(Squadron s, Vector2 place, Ship self)
        {
            var at = s.centre + place;
            if (!Afloat(s, at)) return false;
            foreach (var other in squadrons)
                foreach (var ship in other.ships)
                    if (ship != self && !ship.leaving && Vector2.Scale(ship.at - at, new Vector2(1, 1.7f)).magnitude < 150 * K) return false;
            return true;
        }

        bool Enter(Squadron s, bool first)
        {
            for (int slot = 0; slot < 3; slot++)
            {
                if (s.ships.Exists(x => x.slot == slot && !x.leaving) || !Find(s, slot, null, out var place)) continue;
                var icon = s.transport ? s.back ? Icon.ShipBack : Icon.Ship : s.back ? Icon.WarshipBack : Icon.Warship;
                var ship = new Ship { slot = slot, place = place, at = s.centre + place - (first ? Vector2.zero : s.facing * (110 * K)), alpha = 0, next = Random.Range(.5f, 2.2f), phase = Random.Range(0, 6f) };
                ship.picture = art.Stand(art.Of(icon), root, ship.at, Width * K, 0);
                if (s.transport) ship.picture.flipX = s.mirror;
                else
                {
                    // It comes in on a curve.
                    ship.heading = s.course + (Random.value < .5f ? -.8f : .8f) * (first ? .4f : 1);
                    ship.picture.sprite = art.Live(Pose.Ship, 0, ship.heading);
                    ship.picture.transform.localScale = Vector3.one * (LiveUnits.ShipScale * K);
                }
                s.ships.Add(ship);
                return true;
            }
            return false;
        }

        void OnShelled(Army guns, Army target)
        {
            if (Of(target) is not { } s) return;
            var by = Of(guns);
            int lost = Lost(s);
            if (lost > 0)
            {
                Doom(s, lost, by);
                return;
            }
            // Every hour that hurts leaves a mark that can be seen.
            var ship = Any(s);
            if (ship == null) return;
            var gun = by != null ? Any(by) : null;
            if (gun != null && !by.transport) Fire(by, gun, s, ship, true);
            else Hurt(ship.at);
        }

        /// <summary>Planes struck this army; the ships it lost sink when the bombs are there.</summary>
        public void Struck(Army target)
        {
            if (Of(target) is not { } s) return;
            for (int i = Lost(s); i > 0; i--)
            {
                var ship = s.ships.FindLast(x => x.Fights && !x.doomed);
                if (ship == null) return;
                ship.doomed = true;
                s.bombed.Add(ship);
            }
        }

        /// <summary>Ships on stage that the rules have just taken.</summary>
        static int Lost(Squadron s)
        {
            int before = s.known, now = s.army.Size, on = 0;
            s.known = now;
            foreach (var x in s.ships) if (x.Fights && !x.doomed) on++;
            if (now == 0) return on;
            return s.transport ? Mathf.Max(0, on - (now + 7) / 8) : Mathf.Min(before - now, Mathf.Max(1, on - 1));
        }

        void Doom(Squadron s, int count, Squadron by)
        {
            for (int i = 0; i < count; i++)
            {
                var ship = s.ships.FindLast(x => x.Fights && !x.doomed);
                if (ship == null) return;
                ship.doomed = true;
                var gun = by != null && !by.transport ? Any(by) : null;
                if (gun == null)
                {
                    Later(s, .2f + i * .3f, () => Sink(s, ship));
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    bool last = k == 1;
                    Later(s, i * .4f + k * .28f, () => Send(by, gun, s, ship, at =>
                    {
                        if (last) Sink(s, ship);
                        else Hurt(at);
                    }, 0));
                }
                // Whatever happens to the missile, the ship is gone.
                Later(s, 4.5f + i * .4f, () => Sink(s, ship));
            }
        }

        static Ship Any(Squadron s)
        {
            Ship pick = null;
            int seen = 0;
            foreach (var x in s.ships) if (x.Fights && x.alpha > .5f && Random.Range(0, ++seen) == 0) pick = x;
            return pick;
        }

        void Later(Squadron s, float wait, Action act) => later.Add((Time.unscaledTime + wait, s, act));

        // ---- Movement and fire ----

        void Move(Squadron s, float now, float dt, bool war)
        {
            var a = s.army;
            if (a.Alive) s.known = a.Size;
            else if (!s.dead)
            {
                s.dead = true;
                // Landed or joined others is not sunk; what sank has been told by its shells or bombs.
                foreach (var x in s.ships) if (x.Fights && !x.doomed) x.leaving = true;
            }
            if (!s.over && now - s.fought > Linger)
            {
                s.over = true;
                foreach (var x in s.ships) if (x.Fights && !x.doomed) x.leaving = true;
            }
            if (a.Alive && !s.over)
            {
                s.centre = Vector2.Lerp(s.centre, Middle(s), 1 - Mathf.Exp(-1.5f * dt));
                if (now > s.check)
                {
                    s.check = now + 2;
                    foreach (var x in s.ships) if (x.Fights && !Free(s, x.place, x) && Find(s, x.slot, x, out var place)) x.place = place;
                }
                int on = 0;
                foreach (var x in s.ships) if (x.Fights && !x.doomed) on++;
                if (on >= Shown(s)) s.refill = now + 5;
                else if (now > s.refill && !Enter(s, false)) s.refill = now + 5;
                // Some have sailed off on their own.
                if (on > Shown(s)) s.ships.FindLast(x => x.Fights && !x.doomed).leaving = true;
            }
            for (int i = s.bombed.Count - 1; i >= 0; i--)
            {
                if (BombsOn(a) > 0) break;
                var ship = s.bombed[i];
                s.bombed.RemoveAt(i);
                Sink(s, ship);
            }
            s.plate = Vector2.Lerp(s.plate, Below(s), 1 - Mathf.Exp(-2 * dt));
            var enemy = s.foe != null ? Of(s.foe) : null;
            for (int i = s.ships.Count - 1; i >= 0; i--)
            {
                var x = s.ships[i];
                if (x.sunk)
                {
                    if (!GoDown(s, x, now, dt)) s.ships.RemoveAt(i);
                    continue;
                }
                x.alpha = Mathf.MoveTowards(x.alpha, x.leaving ? 0 : 1, dt * 1.6f);
                if (x.leaving && x.alpha <= 0)
                {
                    Object.Destroy(x.picture.gameObject);
                    s.ships.RemoveAt(i);
                    continue;
                }
                float sway = now * .3f + x.phase;
                x.at = Vector2.Lerp(x.at, s.centre + x.place + (s.transport ? Vector2.zero : s.facing * (Mathf.Sin(sway) * 15 * K)), 1 - Mathf.Exp(-1.2f * dt));
                x.picture.transform.localPosition = x.at + new Vector2(0, Mathf.Sin(now * 1.5f + x.phase) * 2 - (s.transport ? 0 : LiveUnits.ShipLow)) * K;
                if (!s.transport)
                {
                    // A straight course is an easy target.
                    x.heading = LiveUnits.Turn(x.heading, s.course + Mathf.Sin(sway * 1.3f) * .17f, dt * .45f);
                    if (enemy != null) x.side = LiveUnits.Side(x.heading, LiveUnits.Heading(enemy.centre - x.at));
                    x.picture.sprite = art.Live(Pose.Ship, x.side, x.heading);
                }
                x.picture.sortingOrder = Order(x.at);
                x.picture.color = new Color(1, 1, 1, x.alpha);
                // The wake behind the stern.
                if (!s.transport)
                {
                    if (Random.value < dt * 13)
                    {
                        var back = LiveUnits.At(x.heading, -1);
                        effects.Spray(On(x, back * 2.15f + LiveUnits.At(x.heading + Mathf.PI / 2, Random.value < .5f ? -.3f : .3f)), back * Random.Range(8, 20), Random.Range(24, 42), Random.Range(1.8f, 3), .4f * x.alpha);
                    }
                }
                else if (Random.value < dt * 6) effects.Spray(x.at + (-s.facing * (Width * .46f) + new Vector2(Random.Range(-6, 6), Waterline(s, x, -s.facing.x > 0 ? .46f : -.46f) + Random.Range(-8, 2))) * K, -s.facing * Random.Range(4, 14), Random.Range(30, 52), Random.Range(1.4f, 2.4f), .42f * x.alpha);
                if (!war || s.over || s.transport || x.leaving || enemy == null) continue;
                x.next -= dt;
                if (x.next > 0) continue;
                x.next = Random.Range(2.1f, 3.3f);
                var prey = Any(enemy);
                if (prey == null) continue;
                if (Random.value < .1f && !enemy.transport) Send(s, x, enemy, prey, Spoil, 150);
                else Fire(s, x, enemy, prey, Random.value < .2f);
            }
            if (s.ships.Count == 0 && (s.over || s.dead)) Remove(s);
        }

        /// <summary>Height of the water at the hull, in points from the middle of the picture.</summary>
        /// <param name="along">From -.5 at the left edge to .5 at the right one, of the picture on screen.</param>
        static float Waterline(Squadron s, Ship x, float along)
        {
            if (!s.transport) return -LiveUnits.ShipLow - .42f * Mathf.Abs(Mathf.Cos(x.heading)) * LiveUnits.Flat * LiveUnits.ShipScale + along * Width * Slope(x);
            var look = LookOf(s);
            return (.5f - look.line - ((s.mirror ? -along : along) + .5f) * look.slope) * Width;
        }

        /// <summary>How the side of a warship rises across the screen.</summary>
        static float Slope(Ship x) => Mathf.Clamp(Mathf.Tan(x.heading) * LiveUnits.Flat, -1.2f, 1.2f);

        static int Order(Vector2 at) => Mathf.RoundToInt((Width * .12f * K - at.y) * 200);

        void Fire(Squadron s, Ship from, Squadron enemy, Ship prey, bool hits)
        {
            var look = LookOf(s);
            for (int i = 0; i < 2; i++)
            {
                bool bow = i == 0, first = i == 0;
                Later(s, i * .16f, () =>
                {
                    if (!from.Fights || !from.picture) return;
                    var muzzle = Place(s, from, bow ? look.bow : look.stern);
                    var ahead = s.facing * (bow ? 1 : -1);
                    if (!s.transport)
                    {
                        // Only the guns on the enemy's end can reach it when they point along the ship.
                        bool fore = from.side == 0 ? Mathf.Cos(LiveUnits.Between(from.heading, LiveUnits.Heading(prey.at - from.at))) > 0 : bow;
                        muzzle = On(from, LiveUnits.ShipMuzzle(from.heading, from.side, fore));
                        ahead = LiveUnits.At(LiveUnits.Barrel(from.heading, from.side, fore), 1);
                    }
                    effects.Flash(muzzle, 120, .11f);
                    effects.Flash(muzzle + ahead * (18 * K), 70, .08f);
                    effects.Smoke(muzzle, 5, false, 40, 24, 1.5f, .55f);
                    if (first) Heard?.Invoke(BattleSound.Gun, muzzle);
                    bool on = hits && bow;
                    var to = prey.at + (on ? new Vector2(Random.Range(-30, 30), 6) : new Vector2(Random.Range(-130, 130), -Random.Range(34, 74))) * K;
                    var shell = new Shell { by = s, on = enemy, target = prey, hits = on, from = muzzle, to = to, start = Time.unscaledTime };
                    shell.shadow = art.Stand(effects.Dot, root, muzzle, 1, BattleEffects.Below + 6);
                    shell.shadow.color = new Color(0, 0, 0, .3f);
                    shell.shadow.transform.localScale = new Vector3(14, 6, 1) * K;
                    shell.body = art.Place(MapShells.Streak, root, muzzle, 46 * K, BattleEffects.Above + 3);
                    shells.Add(shell);
                });
            }
        }

        void Fly(float now)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                float t = (now - s.start) / ShellSeconds;
                if (t < 1)
                {
                    Vector2 way = s.to - s.from, ground = s.from + way * t, slope = way + new Vector2(0, Mathf.Cos(t * Mathf.PI) * Mathf.PI * ShellTop * K);
                    s.body.transform.localPosition = ground + new Vector2(0, Mathf.Sin(t * Mathf.PI) * ShellTop * K);
                    s.body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(slope.y, slope.x) * Mathf.Rad2Deg);
                    s.shadow.transform.localPosition = ground - new Vector2(0, 30 * (1 - t) * K);
                    continue;
                }
                if (s.hits && s.target.Fights) Hurt(s.to);
                else if (Land(s.to)) effects.Hit(s.to, .9f);
                else effects.Splash(s.to, Random.Range(.75f, 1.1f));
                Drop(i);
            }
        }

        void Hurt(Vector2 at)
        {
            effects.Flash(at, 120, .12f);
            effects.Fireball(at, .38f, 8);
            effects.Smoke(at, 4, true, 56, 22, 2, .6f);
            Heard?.Invoke(BattleSound.Tank, at);
        }

        /// <summary>A missile leaves its cell straight up and turns towards the enemy.</summary>
        /// <param name="shot">Points before its goal at which the guns of the enemy bring it down; 0 when they do not.</param>
        void Send(Squadron s, Ship from, Squadron enemy, Ship prey, Action<Vector2> hit, float shot)
        {
            if (!from.picture || !prey.picture) return;
            missiles.Launch(Launcher(s, from), Mathf.PI / 2 - Mathf.Sign(s.facing.x) * .12f, () => prey.picture && !prey.sunk ? prey.at + new Vector2(0, 6 * K) : null, hit, .42f, 3.4f, 150, shot, at =>
            {
                if (!prey.Fights || Random.value > .5f) return;
                var gun = Gatling(enemy, prey) + new Vector2(0, 14 * K);
                effects.Tracer(gun, at + Random.insideUnitCircle * (9 * K), true);
                effects.Flash(gun, 22, .04f);
            });
        }

        void Spoil(Vector2 at)
        {
            effects.Flash(at, 110, .15f);
            effects.Fireball(at, .42f, 8);
            effects.Smoke(at, 5, false, 50, 24, 1.7f, .6f);
        }

        // ---- Sinking ----

        void Sink(Squadron s, Ship x)
        {
            if (x.sunk || !x.picture) return;
            x.sunk = true;
            x.sunkAt = Time.unscaledTime;
            Vector2 at = x.at, along = new(Width * K, 0);
            effects.Blast(at + new Vector2(0, 10) * K);
            effects.After(at);
            stages.Shake(10);
            Heard?.Invoke(BattleSound.Blast, at);
            Later(s, .35f, () => { effects.Fireball(at + along * .2f - new Vector2(0, 12) * K, .7f, 12); effects.Flash(at + along * .2f, 160, .2f); });
            Later(s, 2.2f, () => { effects.Fireball(at - along * .16f, .6f, 10); effects.Flash(at - along * .16f, 150, .2f); });
            for (int i = 0; i < 8; i++) Later(s, Random.Range(.2f, .9f), () => effects.Splash(at + along * Random.Range(-.45f, .45f) - new Vector2(0, Random.Range(14, 46)) * K, Random.Range(.35f, .6f)));
            x.cut = art.SceneMaterial(x.picture.sprite.texture);
            var look = LookOf(s);
            x.cut.SetVector("_Line", new Vector4(at.x, at.y + Waterline(s, x, 0) * K, s.transport ? s.mirror ? -look.slope : look.slope : -Slope(x), 1));
            x.picture.sharedMaterial = x.cut;
            x.oil = art.Stand(effects.Scorch, root, at - new Vector2(0, 16) * K, 1, BattleEffects.Below + 1);
            x.oil.transform.localScale = new Vector3(Width * 1.1f, Width * .42f, 1) * K;
            x.oil.color = Color.clear;
        }

        /// <summary>Burns, leans over and slides under; false when nothing is left.</summary>
        bool GoDown(Squadron s, Ship x, float now, float dt)
        {
            float t = now - x.sunkAt, under = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, 6, t));
            float dark = Mathf.Clamp01(t / 1.2f), fire = 1 - Mathf.InverseLerp(3.4f, 5.4f, t), ends = 1 - Mathf.InverseLerp(9, 11, t);
            x.oil.color = new Color(1, 1, 1, .5f * Mathf.InverseLerp(1.5f, 6, t) * ends);
            if (t > SinkSeconds + 4.4f)
            {
                Drop(x);
                return false;
            }
            if (x.picture.enabled && under >= 1) x.picture.enabled = false;
            // The bow, at the side it faces, rises last.
            float lean = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 4.8f, t)) * .52f * Mathf.Sign(s.facing.x);
            x.picture.transform.localPosition = x.at - new Vector2(0, under * Width * .62f + (s.transport ? 0 : LiveUnits.ShipLow)) * K;
            x.picture.transform.localRotation = Quaternion.Euler(0, 0, lean * Mathf.Rad2Deg);
            x.picture.color = Color.Lerp(Color.white, new Color(.3f, .27f, .25f), dark);
            if (fire > 0) effects.Burn(x.at + new Vector2(-s.facing.x * .06f * Width, -under * Width * .3f) * K, dt * 1.5f, fire);
            if (t < 6.5f && Random.value < dt * 16)
            {
                float along = Random.Range(-.42f, .42f);
                effects.Spray(x.at + new Vector2(along * Width, Waterline(s, x, along) + Random.Range(-5, 3)) * K, new Vector2(Random.Range(-10, 10), Random.Range(4, 22)), Random.Range(24, 40), Random.Range(.6f, 1.2f), .7f);
            }
            if (t is > 1 and < 7 && Random.value < dt * 1.6f) effects.Ripple(x.at + new Vector2(Random.Range(-40, 40), -34) * K, Random.Range(160, 260), 2.6f, .3f);
            return true;
        }

        // ---- Clearing away ----

        void Drop(int i)
        {
            Object.Destroy(shells[i].body.gameObject);
            Object.Destroy(shells[i].shadow.gameObject);
            shells.RemoveAt(i);
        }

        static void Drop(Ship x)
        {
            Object.Destroy(x.picture.gameObject);
            if (x.oil) Object.Destroy(x.oil.gameObject);
            if (x.cut) Object.Destroy(x.cut);
        }

        void Remove(Squadron s)
        {
            foreach (var x in s.ships) Drop(x);
            for (int i = shells.Count - 1; i >= 0; i--) if (shells[i].by == s || shells[i].on == s) Drop(i);
            later.RemoveAll(x => x.squadron == s);
            squadrons.Remove(s);
        }

        void Clear()
        {
            while (squadrons.Count > 0) Remove(squadrons[^1]);
            missiles.Clear();
        }
    }
}
