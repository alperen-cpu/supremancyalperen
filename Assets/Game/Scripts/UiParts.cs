using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Small building blocks the panels share.</summary>
    public static class UiParts
    {
        public static VisualElement Box(VisualElement parent, string style)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(style);
            parent?.Add(box);
            return box;
        }

        public static VisualElement Picture(VisualElement parent, Sprite sprite, string style)
        {
            var picture = Box(parent, style);
            SetPicture(picture, sprite);
            return picture;
        }

        public static void SetPicture(VisualElement picture, Sprite sprite) => picture.style.backgroundImage = new StyleBackground(sprite);

        public static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent?.Add(label);
            return label;
        }

        public static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    /// <summary>Pause bars, or one to three play arrows.</summary>
    public class SpeedIcon : VisualElement
    {
        readonly int arrows;

        public SpeedIcon(int arrows)
        {
            this.arrows = arrows;
            pickingMode = PickingMode.Ignore;
            AddToClassList("speed-icon");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            Rect r = contentRect;
            p.fillColor = resolvedStyle.color;
            if (arrows == 0)
            {
                Shape(p, r.x + r.width * .28f, r.y, r.x + r.width * .43f, r.y, r.x + r.width * .43f, r.yMax, r.x + r.width * .28f, r.yMax);
                Shape(p, r.x + r.width * .57f, r.y, r.x + r.width * .72f, r.y, r.x + r.width * .72f, r.yMax, r.x + r.width * .57f, r.yMax);
                return;
            }
            float w = r.width / 3, x = r.center.x - w * arrows / 2;
            for (int i = 0; i < arrows; i++, x += w) Shape(p, x, r.y, x + w, r.center.y, x, r.yMax);
        }

        static void Shape(Painter2D p, params float[] xy)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i], xy[i + 1]));
            p.ClosePath();
            p.Fill();
        }
    }
}
