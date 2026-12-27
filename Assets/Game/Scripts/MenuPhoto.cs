using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The photograph behind the menu. In landscape it fills the screen, in portrait its upper part; it darkens where text stands.</summary>
    public class MenuPhoto : VisualElement
    {
        const int Rows = 40;
        /// <summary>How much of a portrait screen the photograph covers.</summary>
        const float TallPart = .6f;
        /// <summary>The soldier, from the left and from the top of the photograph.</summary>
        static readonly Vector2 Middle = new(.53f, .6f);

        /// <summary>The colour of .menu in Map.uss.</summary>
        static readonly Color Under = new Color32(11, 16, 18, 255);

        readonly Texture2D picture;
        float time;
        bool full;

        public MenuPhoto(Texture2D picture)
        {
            this.picture = picture;
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            AddToClassList("menu-photo");
            generateVisualContent += Draw;
        }

        /// <summary>Pages with a lot to read need a quiet photograph.</summary>
        public bool Full
        {
            set
            {
                full = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>The camera breathes a little.</summary>
        public void Tick(float dt)
        {
            time += dt;
            float near = 1.022f - .022f * Mathf.Cos(time * 2 * Mathf.PI / 52);
            style.scale = new Scale(new Vector2(near, near));
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (!(r.width > 0) || !(r.height > 0) || !picture) return;
            bool wide = r.width > r.height;
            float high = wide ? r.height : r.height * TallPart;
            float scale = Mathf.Max(r.width / picture.width, high / picture.height);
            var part = new Vector2(r.width / (picture.width * scale), high / (picture.height * scale));
            float left = (1 - part.x) * Middle.x, top = (1 - part.y) * Middle.y;
            var mesh = context.Allocate((Rows + 1) * 2, Rows * 6, picture);
            for (int i = 0; i <= Rows; i++)
            {
                float down = (float)i / Rows, light = wide ? Wide(down) : Tall(down);
                if (full) light *= .3f;
                var tint = new Color(light, light, light);
                float y = r.y + high * down, v = 1 - top - part.y * down;
                mesh.SetNextVertex(new Vertex { position = new Vector3(r.x, y, Vertex.nearZ), tint = tint, uv = new Vector2(left, v) });
                mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, y, Vertex.nearZ), tint = tint, uv = new Vector2(left + part.x, v) });
            }
            for (int i = 0; i < Rows * 2; i += 2)
                foreach (int corner in new[] { i, i + 1, i + 3, i, i + 3, i + 2 }) mesh.SetNextIndex((ushort)corner);
            if (wide) return;
            // Ends in the colour of the menu, without an edge.
            Color end = Under, clear = Under;
            clear.a = 0;
            FacePaint.Quad(context, Rect.MinMaxRect(r.x, r.y + high * .7f, r.xMax, r.y + high), clear, clear, end, end);
        }

        static float Wide(float down) => Mathf.Lerp(.5f, 1, down / .24f) * Mathf.Lerp(1, .09f, (down - .54f) / .46f);

        static float Tall(float down) => Mathf.Lerp(.35f, 1, down / .36f) * Mathf.Lerp(1, .3f, (down - .6f) / .4f);
    }

    /// <summary>Darkness rising from the foot of a picture, so that words can be read on it.</summary>
    public class FootShade : VisualElement
    {
        const float Solid = .24f, End = .62f;
        static readonly Color Dark = new(12 / 255f, 18 / 255f, 20 / 255f);

        public FootShade()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("foot-shade");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (!(r.width > 0) || !(r.height > 0)) return;
            Color clear = Dark;
            clear.a = 0;
            float from = r.yMax - r.height * End, to = r.yMax - r.height * Solid;
            FacePaint.Quad(context, Rect.MinMaxRect(r.xMin, from, r.xMax, to), clear, clear, Dark, Dark);
            FacePaint.Quad(context, Rect.MinMaxRect(r.xMin, to, r.xMax, r.yMax), Dark, Dark, Dark, Dark);
        }
    }
}
