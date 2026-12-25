using UnityEngine;

namespace Game
{
    /// <summary>Tells at once whether a place is land and in which province; drawn a single time when the map is loaded.</summary>
    public class LandMask
    {
        /// <summary>Map units, about five kilometres.</summary>
        const float Cell = .05f;

        /// <summary>0 water, 1 land outside the game, else the province from 2 on.</summary>
        readonly short[] land;
        readonly int width, height;
        readonly Vector2 low;

        public LandMask(MapData data)
        {
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            void Reach(float[] verts)
            {
                for (int i = 0; i < verts.Length; i += 2)
                {
                    min = Vector2.Min(min, new Vector2(verts[i], verts[i + 1]));
                    max = Vector2.Max(max, new Vector2(verts[i], verts[i + 1]));
                }
            }
            Reach(data.backVerts);
            foreach (var p in data.provinces) Reach(p.verts);
            low = min;
            width = (int)((max.x - min.x) / Cell) + 1;
            height = (int)((max.y - min.y) / Cell) + 1;
            land = new short[width * height];
            Draw(data.backVerts, data.backTris, 1);
            for (int i = 0; i < data.provinces.Length; i++) Draw(data.provinces[i].verts, data.provinces[i].tris, (short)(i + 2));
        }

        public bool IsLand(Vector2 at) => At(at) > 0;
        /// <summary>The province there, or below 0.</summary>
        public int ProvinceAt(Vector2 at) => At(at) - 2;

        int At(Vector2 at)
        {
            int x = Mathf.FloorToInt((at.x - low.x) / Cell), y = Mathf.FloorToInt((at.y - low.y) / Cell);
            return x >= 0 && y >= 0 && x < width && y < height ? land[y * width + x] : 0;
        }

        void Draw(float[] verts, int[] tris, short mark)
        {
            // In cells, with their middles at whole numbers.
            Vector2 Corner(int i) => (new Vector2(verts[2 * i], verts[2 * i + 1]) - low) / Cell - new Vector2(.5f, .5f);
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector2 a = Corner(tris[t]), b = Corner(tris[t + 1]), c = Corner(tris[t + 2]);
                // Islands smaller than a cell count too.
                Mark(a, mark);
                Mark(b, mark);
                Mark(c, mark);
                int from = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), to = Mathf.Min(height - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (int y = from; y <= to; y++)
                {
                    float left = float.MaxValue, right = float.MinValue;
                    Cross(a, b);
                    Cross(b, c);
                    Cross(c, a);
                    void Cross(Vector2 p, Vector2 q)
                    {
                        if (p.y > y == q.y > y) return;
                        float x = p.x + (q.x - p.x) * (y - p.y) / (q.y - p.y);
                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x);
                    }
                    for (int x = Mathf.Max(0, Mathf.CeilToInt(left)), last = Mathf.Min(width - 1, Mathf.FloorToInt(right)); x <= last; x++) land[y * width + x] = mark;
                }
            }
        }

        void Mark(Vector2 p, short mark)
        {
            int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
            if (x >= 0 && y >= 0 && x < width && y < height) land[y * width + x] = mark;
        }
    }
}
