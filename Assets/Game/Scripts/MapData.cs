using System;
using UnityEngine;

namespace Game
{
    [Serializable]
    public class MapData
    {
        public CountryData[] countries;
        public ProvinceData[] provinces;
        public BorderData[] borders;
        public float[] backVerts;
        public int[] backTris;

        public static MapData Load(TextAsset json) => JsonUtility.FromJson<MapData>(json.text);
    }

    /// <summary>Ways by ship, from Tools/MapBake/sea.py.</summary>
    [Serializable]
    public class SeaData
    {
        public LaneData[] lanes;
    }

    [Serializable]
    public class LaneData
    {
        public int a, b;
        public float[] p;
    }

    [Serializable]
    public class CountryData
    {
        public string code, name, label, color;
        public bool playable;
        /// <summary>Starting income as a multiple of the usual one; more for countries in a hard place.</summary>
        public float income;
        /// <summary>Through decimal, so that 1.3 is exactly that and the same on every device.</summary>
        public double Share => (double)(decimal)income;
        /// <summary>The same against easy computers; 0 when it is no other.</summary>
        public float easy;
        /// <summary>Extra infantry in each of its provinces against easy computers.</summary>
        public int guard;
        public double ShareAt(Rules.Difficulty level) => level == Rules.Difficulty.Easy && easy > 0 ? (double)(decimal)easy : Share;
        public float x, y, size;
    }

    [Serializable]
    public class ProvinceData
    {
        public string name;
        public int country, area;
        /// <summary>Index of <see cref="Rules.Resource"/> this province specialises in.</summary>
        public int resource;
        public bool capital, coast;
        public float x, y;
        public float[] verts;
        public int[] tris;
        public RingData[] rings;
        public int[] neighbors;
    }

    [Serializable]
    public class RingData
    {
        public float[] p;
    }

    /// <summary>Shared edge between two regions. Region a is on the right of the path; b is -1 for sea and below -1 for land outside the game.</summary>
    [Serializable]
    public class BorderData
    {
        public int a, b;
        public float[] p;
    }
}
