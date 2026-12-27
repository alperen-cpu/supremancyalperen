using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>Creates the materials and renderers all map layers share.</summary>
    public class MapDraw
    {
        public const int OrderShore = 0, OrderOutside = 1, OrderLand = 2, OrderEdge = 3, OrderTint = 4, OrderScar = 5, OrderProvince = 6, OrderRoad = 7,
            OrderGlow = 8, OrderCountry = 9, OrderSelect = 10, OrderWire = 12, OrderCity = 14, OrderText = 15;

        readonly Shader fillShader, lineShader, routeShader, radarShader;
        readonly Transform parent;

        public MapDraw(Shader fillShader, Shader lineShader, Shader routeShader, Shader radarShader, Transform parent)
        {
            this.fillShader = fillShader;
            this.lineShader = lineShader;
            this.routeShader = routeShader;
            this.radarShader = radarShader;
            this.parent = parent;
        }

        public Material Fill(Color color, float noise, int stencil)
        {
            var m = new Material(fillShader) { color = color };
            m.SetFloat("_Noise", noise);
            m.SetFloat("_Ref", stencil);
            m.SetFloat("_Bright", 1);
            return m;
        }

        /// <summary>Marks and plates stay bright; what belongs to the land itself grows dark at night.</summary>
        public static Material Ground(Material m)
        {
            m.SetFloat("_Bright", 0);
            return m;
        }

        public Material Line(Color color, float world, float pixels) => Line(color, color, world, pixels, 0, 0, BlendOp.Add);

        public Material Line(Color color, Color fadeColor, float world, float pixels, float fade, int stencil, BlendOp op)
        {
            var m = new Material(lineShader) { color = color };
            m.SetColor("_FadeColor", fadeColor);
            m.SetFloat("_World", world);
            m.SetFloat("_Pixels", pixels);
            m.SetFloat("_Fade", fade);
            m.SetFloat("_Ref", stencil);
            m.SetFloat("_Comp", (float)(stencil > 0 ? CompareFunction.Equal : CompareFunction.Always));
            m.SetFloat("_Op", (float)op);
            m.SetFloat("_Bright", 1);
            return m;
        }

        /// <summary>The scope of a radar; its mesh is a square from -1 to 1.</summary>
        public Material Radar(float radius)
        {
            var m = new Material(radarShader);
            m.SetFloat("_Radius", radius);
            return m;
        }

        /// <summary>A band with chevrons running along it and an arrow head at the start of its strip.</summary>
        public Material Route(Color band, Color chevrons, float pixels, float alpha, float speed)
        {
            var m = new Material(routeShader) { color = band };
            m.SetColor("_Bright", chevrons);
            m.SetFloat("_Pixels", pixels);
            m.SetFloat("_Alpha", alpha);
            m.SetFloat("_Speed", speed);
            return m;
        }

        public MeshFilter Add(string label, Mesh mesh, Material material, int order, Transform under = null)
        {
            var go = new GameObject(label);
            go.transform.SetParent(under ? under : parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.sortingOrder = order;
            return filter;
        }
    }
}
