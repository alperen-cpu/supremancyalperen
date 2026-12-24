using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Darkens the living map under the menu text and towards the rim of the screen.</summary>
    public class MenuShade : VisualElement
    {
        const int Columns = 40, Rows = 26;
        static readonly Color Dark = new(6 / 255f, 10 / 255f, 14 / 255f);

        bool full;

        public MenuShade()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("menu-shade");
            generateVisualContent += Draw;
        }

        /// <summary>Pages with a lot to read need the whole map to be quiet.</summary>
        public bool Full
        {
            set
            {
                full = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height;
            if (!(w > 0) || !(h > 0)) return;
            var mesh = context.Allocate((Columns + 1) * (Rows + 1), Columns * Rows * 6);
            for (int r = 0; r <= Rows; r++)
                for (int c = 0; c <= Columns; c++)
                {
                    float x = w * c / Columns, y = h * r / Rows;
                    var color = Dark;
                    color.a = Alpha(x, y, w, h);
                    mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color });
                }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int a = r * (Columns + 1) + c, b = a + Columns + 1;
                    foreach (int v in new[] { a, a + 1, b, b, a + 1, b + 1 }) mesh.SetNextIndex((ushort)v);
                }
        }

        float Alpha(float x, float y, float w, float h)
        {
            float light;
            if (w > h)
            {
                // Same numbers as in the approved drawing, which was 900 high.
                float unit = h / 900, left = x / (900 * unit);
                light = 1 - (left < .38f ? Mathf.Lerp(.96f, .86f, left / .38f) : Mathf.Lerp(.86f, 0, (left - .38f) / .62f));
                light *= Mathf.Clamp01(y / (330 * unit));
                light *= 1 - .85f * Mathf.Clamp01((Vector2.Distance(new Vector2(x, y), new Vector2(w * .6f, 470 * unit)) - 380 * unit) / (620 * unit));
            }
            else
            {
                float down = y / h;
                light = 1 - .95f * Mathf.SmoothStep(0, 1, (down - .42f) / .22f);
                light *= Mathf.Lerp(.15f, 1, down / .14f);
            }
            // The drawing was mixed in gamma space, the game mixes in linear.
            return 1 - Mathf.GammaToLinearSpace(Mathf.Clamp01(light) * (full ? .45f : 1));
        }
    }

    /// <summary>A round button face with a play arrow.</summary>
    public class PlayMark : VisualElement
    {
        public PlayMark()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("play-mark");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var middle = contentRect.center;
            float r = contentRect.width * .2f;
            p.fillColor = resolvedStyle.color;
            p.BeginPath();
            p.MoveTo(middle + new Vector2(-r * .75f, -r));
            p.LineTo(middle + new Vector2(r * 1.15f, 0));
            p.LineTo(middle + new Vector2(-r * .75f, r));
            p.ClosePath();
            p.Fill();
        }
    }
}
