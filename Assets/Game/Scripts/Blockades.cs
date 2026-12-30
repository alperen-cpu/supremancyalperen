using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>A broken gold ring around every harbour that warships keep closed.</summary>
    public class Blockades
    {
        const int Dashes = 32;
        const float Farthest = 15, Turn = 1.6f, Fade = 3;

        class Ring
        {
            public Transform root, line;
            public Material edge, fill;
            public float alpha;
        }

        static readonly Color Gold = new(.93f, .68f, .2f), Red = new(.93f, .27f, .16f);

        readonly World world;
        readonly MapDraw draw;
        readonly Transform parent;
        readonly Dictionary<int, Ring> rings = new();
        readonly List<int> gone = new();
        Mesh dashes, disc;

        public int Viewer { get; set; }

        public Blockades(World world, MapDraw draw, Transform parent) => (this.world, this.draw, this.parent) = (world, draw, parent);

        /// <summary>Whether the player is told that this harbour is closed.</summary>
        public static bool Shown(World world, int viewer, int province) => world.BlockaderOf(province) >= 0 && world.Knows(viewer, world.OwnerOf(province));

        public void Tick(float zoom)
        {
            bool near = zoom < Farthest;
            for (int p = 0; p < world.ProvinceCount; p++) if (near && !rings.ContainsKey(p) && Shown(world, Viewer, p)) rings[p] = Make(p);
            foreach (var (p, r) in rings)
            {
                bool on = near && Shown(world, Viewer, p);
                r.alpha = Mathf.MoveTowards(r.alpha, on ? 1 : 0, Time.unscaledDeltaTime * Fade);
                if (r.alpha <= 0 && !on)
                {
                    gone.Add(p);
                    continue;
                }
                // Against the player it is red.
                var color = world.OwnerOf(p) == Viewer ? Red : Gold;
                r.edge.color = new Color(color.r, color.g, color.b, r.alpha);
                r.fill.color = new Color(1, color.g * .7f, .1f, (.13f + .03f * Mathf.Sin(Time.unscaledTime * 2.2f)) * r.alpha);
                r.line.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * Turn);
            }
            foreach (int p in gone)
            {
                Object.Destroy(rings[p].edge);
                Object.Destroy(rings[p].fill);
                Object.Destroy(rings[p].root.gameObject);
                rings.Remove(p);
            }
            gone.Clear();
        }

        Ring Make(int province)
        {
            if (!dashes) (dashes, disc) = (Broken(), Disc());
            var (x, y) = world.HarbourOf(province);
            var r = new Ring { root = new GameObject("Abluka").transform, edge = draw.Fill(Gold, 0, 0), fill = draw.Fill(Gold, 0, 0) };
            r.root.SetParent(parent, false);
            r.root.localPosition = new Vector2((float)x, (float)y) / (float)GameSession.KilometresPerUnit;
            r.root.localScale = Vector3.one * (float)(Balance.BlockadeRange / GameSession.KilometresPerUnit);
            draw.Add("İçi", disc, r.fill, MapDraw.OrderSelect, r.root);
            r.line = draw.Add("Kenarı", dashes, r.edge, MapDraw.OrderWire, r.root).transform;
            return r;
        }

        static Mesh Broken()
        {
            const int steps = 5;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int d = 0; d < Dashes; d++)
                for (int i = 0; i <= steps; i++)
                {
                    float a = (d + .62f * i / steps) * 2 * Mathf.PI / Dashes;
                    var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a));
                    verts.Add(way * .982f);
                    verts.Add(way * 1.018f);
                    if (i == steps) continue;
                    int n = verts.Count - 2;
                    tris.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
                }
            return Made("Kesik halka", verts, tris);
        }

        static Mesh Disc()
        {
            const int steps = 64;
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int i = 0; i < steps; i++)
            {
                float a = i * 2 * Mathf.PI / steps;
                verts.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a)));
                tris.AddRange(new[] { 0, (i + 1) % steps + 1, i + 1 });
            }
            return Made("Halka içi", verts, tris);
        }

        static Mesh Made(string name, List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
