using UnityEngine;

namespace Game
{
    /// <summary>The moving pictures of Tools/Art/live.py, in the order of live.json.</summary>
    public enum Pose
    {
        /// <summary>A tank without its turret.</summary>
        Hull,
        /// <summary>1 with the barrel thrown back.</summary>
        Turret,
        Run,
        /// <summary>1 in the moment of a shot.</summary>
        Stand,
        Kneel, Fall,
        /// <summary>A howitzer and its crew: the shell is brought (0 to 2), rammed in (3), fired (4), and the barrel comes back (5).</summary>
        Gun,
        /// <summary>A warship with its guns ahead and astern (0), to port (1) or to starboard (2).</summary>
        Ship,
        /// <summary>A truck full of soldiers, and one that tows a howitzer.</summary>
        Truck, Tow,
        /// <summary>Air defence without its launcher.</summary>
        Flak,
        /// <summary>1 with half of its missiles gone.</summary>
        Launcher,
        /// <summary>The ship that carries an army.</summary>
        Landing
    }

    /// <summary>
    /// Where things are on the moving pictures. A heading is an angle on the ground, 0 to the right and a quarter turn away from
    /// the viewer, who looks down at a slant: the ground is <see cref="Flat"/> as deep as wide. Lengths are those of the models;
    /// a tank is 2.4 long and a man 1.75 tall. Every picture stands on the middle of its unit.
    /// </summary>
    public static class LiveUnits
    {
        public const float Flat = .5485f, Up = .836f;
        /// <summary>How far a man gets with two steps.</summary>
        public const float Stride = 2.3f;
        /// <summary>Points for one length of the models beside a tank of 150 points.</summary>
        public const float TankScale = 52, ManScale = 34, GunScale = 35, ShipScale = 45, TruckScale = 50, TowScale = 42, FlakScale = 50;
        /// <summary>How far the middle of a unit is below that of the picture it used to have, in points.</summary>
        public const float TankLow = 18, ManLow = 22, GunLow = 21, ShipLow = 28, FlakLow = 22;
        const float Tau = 2 * Mathf.PI, Broadside = 1.35f;

        static readonly int[] Steps = { 1, 2, 8, 2, 2, 4, 6, 3, 1, 1, 1, 2, 1 }, Turns = { 32, 32, 8, 8, 8, 8, 16, 32, 32, 32, 32, 32, 32 };

        public static int Cell(Pose pose, int step, float heading)
        {
            int start = 0, turns = Turns[(int)pose];
            for (int i = 0; i < (int)pose; i++) start += Steps[i] * Turns[i];
            int turn = Mathf.RoundToInt(heading / Tau * turns) % turns;
            return start + Mathf.Clamp(step, 0, Steps[(int)pose] - 1) * turns + (turn < 0 ? turn + turns : turn);
        }

        /// <summary>The same position in other clothes; only men on foot have pictures of their own for that.</summary>
        /// <param name="men">0 for those in the row of the poses, the others follow behind all of them.</param>
        public static int Dressed(int cell, int men)
        {
            int first = Cell(Pose.Run, 0, 0), count = Cell(Pose.Gun, 0, 0) - first;
            return men == 0 || cell < first || cell >= first + count ? cell : Cell(Pose.Landing, 0, 0) + Turns[(int)Pose.Landing] + (men - 1) * count + cell - first;
        }

        /// <summary>Whether men on foot are on this picture of Tools/Art/livepack.py.</summary>
        public static bool IsMen(int sheet) => sheet is 1 or > 6;

        /// <summary>A place on or above the ground, seen from the middle of a unit.</summary>
        public static Vector2 At(float heading, float ahead, float high = 0) => new(Mathf.Cos(heading) * ahead, Mathf.Sin(heading) * Flat * ahead + high * Up);

        /// <summary>The heading that points this way on the screen.</summary>
        public static float Heading(Vector2 way) => Mathf.Atan2(way.y / Flat, way.x);

        /// <summary>From one heading to another, the short way round.</summary>
        public static float Between(float from, float to) => Mathf.Repeat(to - from + Mathf.PI, Tau) - Mathf.PI;
        public static float Turn(float from, float to, float most) => from + Mathf.Clamp(Between(from, to), -most, most);

        public static Vector2 TankMuzzle(float aim) => At(aim, 2.2f, .77f);
        public static Vector2 ManMuzzle(float heading, bool kneels) => At(heading, 1.08f, kneels ? 1.06f : 1.48f);
        public static Vector2 GunMuzzle(float heading) => At(heading, 1.5f, 1.55f);

        /// <summary>The ring its launcher turns on, seen from the middle of an air defence.</summary>
        public static Vector2 FlakRing(float heading) => At(heading, -.5f);
        public static Vector2 FlakMuzzle(float heading, float aim) => FlakRing(heading) + At(aim, .45f, 1.75f);

        /// <summary>What the crew of a gun does.</summary>
        /// <param name="since">Seconds since the last shot.</param>
        /// <param name="left">Seconds until the next one.</param>
        public static int Crew(float since, float left) => since < .25f ? 4 : since < .6f ? 5 : left > 1.8f ? 0 : left > 1.4f ? 1 : left > 1 ? 2 : 3;

        /// <summary>Where the guns of a ship point when its enemy lies in this direction.</summary>
        public static int Side(float heading, float to)
        {
            float off = Between(heading, to);
            return Mathf.Abs(off) < Broadside / 2 || Mathf.Abs(off) > Mathf.PI - Broadside / 2 ? 0 : off > 0 ? 1 : 2;
        }

        /// <summary>The way the forward or the after gun points.</summary>
        public static float Barrel(float heading, int side, bool bow)
        {
            float turn = side == 0 ? 0 : side == 1 ? Broadside : -Broadside;
            return bow ? heading + turn : heading + Mathf.PI - turn;
        }

        public static Vector2 ShipMuzzle(float heading, int side, bool bow) => At(heading, bow ? 1.3f : -1.62f, .93f) + At(Barrel(heading, side, bow), .72f);
    }

    /// <summary>One unit on the map as it moves and fights.</summary>
    public class LiveFigure
    {
        public enum Look { Tank, Squad, Gun, Ship, Truck, Tow, Flak, Landing }

        /// <summary>Where the men of a squad stand and who of them kneels.</summary>
        static readonly Vector2[] Men = { new(.42f, -.42f), new(-.12f, .34f), new(-.6f, -.24f) };

        readonly GameArt art;
        readonly SpriteRenderer[] parts = new SpriteRenderer[3];
        readonly int[] cells = { -1, -1, -1 };
        Look look;
        int country;
        Vector2 place;
        float width;
        bool shown = true;

        public LiveFigure(GameArt art, Transform root, int order)
        {
            this.art = art;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = art.Place(null, i == 0 ? root : parts[0].transform, Vector2.zero, 1, order);
                // Of the same order the closer one covers the other.
                if (i > 0) parts[i].transform.localPosition = new Vector3(0, 0, -.1f * i);
                parts[i].enabled = i == 0;
            }
        }

        public bool Enabled
        {
            get => shown;
            set
            {
                if (shown == value) return;
                shown = value;
                Switch();
            }
        }

        int Count => look is Look.Tank or Look.Flak ? 2 : look == Look.Squad ? 3 : 1;

        void Switch()
        {
            for (int i = 0; i < parts.Length; i++) parts[i].enabled = shown && i < Count;
        }

        /// <param name="width">How wide a tank would be there.</param>
        /// <param name="country">Whose uniform it wears.</param>
        public void Wear(Look what, Vector2 at, float width, int country)
        {
            (look, this.width, this.country) = (what, width, country);
            System.Array.Fill(cells, -1);
            // A picture of a unit is 176 points wide where a tank has its usual size.
            var (scale, low) = what switch
            {
                Look.Tank => (LiveUnits.TankScale / 176, .05f), Look.Squad => (.34f, .2f), Look.Gun => (LiveUnits.GunScale / 130, .1f),
                Look.Truck => (LiveUnits.TruckScale / 176, .08f), Look.Tow => (LiveUnits.TowScale / 176, .08f), Look.Flak => (LiveUnits.FlakScale / 176, .1f),
                _ => (LiveUnits.ShipScale / 230, .12f)
            };
            parts[0].transform.localScale = Vector3.one * (width * scale);
            place = at - new Vector2(0, width * low) + (what == Look.Squad ? Spot(0) * (width * scale) : Vector2.zero);
            parts[0].transform.localPosition = place;
            for (int i = 1; i < parts.Length; i++)
            {
                var p = what == Look.Squad ? Spot(i) - Spot(0) : Vector2.zero;
                parts[i].transform.localPosition = new Vector3(p.x, p.y, what == Look.Squad ? p.y * .5f : -.1f);
            }
            Switch();
        }

        static Vector2 Spot(int man) => new(Men[man].x, Men[man].y * LiveUnits.Flat);

        /// <param name="aim">Where its guns point.</param>
        /// <param name="fight">Seconds it has been shooting, or below 0.</param>
        public void Show(float heading, float aim, float fight)
        {
            if (!shown) return;
            // What is long stands higher when it points up or down, clear of the plate below.
            float rise = look switch { Look.Tow => .22f, Look.Ship or Look.Landing => .1f, Look.Truck or Look.Flak => .07f, _ => 0 };
            if (rise > 0) parts[0].transform.localPosition = place + new Vector2(0, rise * width * Mathf.Abs(Mathf.Sin(heading)));
            switch (look)
            {
                case Look.Tank:
                    Set(0, Pose.Hull, 0, heading);
                    Set(1, Pose.Turret, fight >= 0 && fight % 2.4f < .2f ? 1 : 0, aim);
                    break;
                case Look.Squad:
                    for (int i = 0; i < 3; i++)
                    {
                        float t = fight + i * .83f;
                        Set(i, i == 0 ? Pose.Kneel : Pose.Stand, fight >= 0 && t % 2.2f < .5f && t * 10 % 1 < .5f ? 1 : 0, aim);
                    }
                    break;
                case Look.Gun:
                    Set(0, Pose.Gun, fight >= 0 ? LiveUnits.Crew(fight % 4.4f, 4.4f - fight % 4.4f) : 0, aim);
                    break;
                case Look.Truck: Set(0, Pose.Truck, 0, heading); break;
                case Look.Tow: Set(0, Pose.Tow, 0, heading); break;
                case Look.Landing: Set(0, Pose.Landing, 0, heading); break;
                case Look.Flak:
                    Set(0, Pose.Flak, 0, heading);
                    // Its radar searches the sky all the time.
                    Set(1, Pose.Launcher, 0, aim + Mathf.Sin(Time.unscaledTime * .4f + parts[0].transform.position.x) * .9f);
                    var ring = LiveUnits.FlakRing(heading);
                    parts[1].transform.localPosition = new Vector3(ring.x, ring.y, -.1f);
                    break;
                default:
                    Set(0, Pose.Ship, fight >= 0 ? LiveUnits.Side(heading, aim) : 0, heading);
                    break;
            }
        }

        void Set(int part, Pose pose, int step, float heading)
        {
            int cell = LiveUnits.Cell(pose, step, heading);
            if (cells[part] == cell) return;
            cells[part] = cell;
            art.Live(parts[part], cell, country, false);
        }
    }
}
