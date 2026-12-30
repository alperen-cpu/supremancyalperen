using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>What another country is to the player, and the one colour that says so everywhere.</summary>
    public enum Side { Own, Ally, Enemy, Unknown }

    public static class Sides
    {
        static readonly Color[] Colors = { new(.93f, .74f, .27f), new(.25f, .62f, 1f), new(.95f, .2f, .13f), new(.5f, .52f, .52f) };
        static readonly Color[] Plates = { new(.23f, .3f, .14f), new(.07f, .26f, .5f), new(.52f, .08f, .06f), new(.2f, .21f, .22f) };

        public static Side Of(World world, int viewer, int country)
        {
            if (viewer == country) return Side.Own;
            var relation = world.RelationOf(viewer, country);
            return relation == Relation.War ? Side.Enemy : relation == Relation.Alliance ? Side.Ally : Side.Unknown;
        }

        public static Color Bright(this Side side) => Colors[(int)side];
        public static Color Plate(this Side side) => Plates[(int)side];

        /// <summary>How the land of a country looks: countries the player knows nothing about lie in the dark.</summary>
        /// <param name="seen">A satellite shows it: half way out of the dark.</param>
        public static Color Land(this Side side, Color color, bool seen = false)
        {
            if (side != Side.Unknown) return color;
            float grey = color.grayscale;
            var dim = Color.Lerp(new Color(grey, grey, grey), color, .5f) * (seen ? .74f : .36f);
            dim.a = 1;
            return dim;
        }
    }
}
