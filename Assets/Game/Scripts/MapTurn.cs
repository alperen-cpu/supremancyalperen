using UnityEngine;

namespace Game
{
    /// <summary>
    /// How far the player has turned the map. The ground lies still and the camera turns; everything that stands on it hangs under
    /// one upright layer that turns with the camera. Places in that layer ("upright") have the top of the screen at +y, so that
    /// whatever is drawn there need not know about the turn. <see cref="In"/> and <see cref="Out"/> lead there and back.
    /// </summary>
    public static class MapTurn
    {
        /// <summary>The turn of the camera in radians, against the clock.</summary>
        public static float Angle { get; private set; }
        static float cos = 1, sin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => Set(0);

        /// <summary>Returns how upright places move by that.</summary>
        public static Spin Set(float angle)
        {
            var spin = new Spin(Angle - angle);
            Angle = angle;
            (cos, sin) = angle == 0 ? (1, 0) : (Mathf.Cos(angle), Mathf.Sin(angle));
            return spin;
        }

        public static bool Turned => Angle != 0;
        /// <summary>From the map to the upright layer.</summary>
        public static Vector2 In(Vector2 map) => new(cos * map.x + sin * map.y, cos * map.y - sin * map.x);
        /// <summary>From the upright layer to the map.</summary>
        public static Vector2 Out(Vector2 upright) => new(cos * upright.x - sin * upright.y, cos * upright.y + sin * upright.x);
    }

    /// <summary>One step of the turn, for places that are kept from picture to picture.</summary>
    public readonly struct Spin
    {
        /// <summary>Radians against the clock.</summary>
        public readonly float Angle;
        readonly float cos, sin;

        public Spin(float angle) => (Angle, cos, sin) = (angle, Mathf.Cos(angle), Mathf.Sin(angle));

        public Vector2 Of(Vector2 v) => new(cos * v.x - sin * v.y, cos * v.y + sin * v.x);
        /// <summary>The same for a distance on ground seen at a slant, so that a formation keeps its depth.</summary>
        public Vector2 Slant(Vector2 v)
        {
            v = Of(new Vector2(v.x, v.y / LiveUnits.Flat));
            return new Vector2(v.x, v.y * LiveUnits.Flat);
        }
        /// <summary>The same for a heading as in <see cref="LiveUnits"/>, on ground seen at a slant.</summary>
        public float Heading(float heading) => LiveUnits.Heading(Of(LiveUnits.At(heading, 1)));
    }
}
