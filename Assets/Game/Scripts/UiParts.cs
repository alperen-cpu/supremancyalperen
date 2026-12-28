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

        /// <summary>The closing cross. Drawn, because the game's font has no such letter and phones show "?" for it.</summary>
        public static Button Cross(Button button)
        {
            button.text = "";
            button.Add(new CrossIcon());
            return button;
        }

        public static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    /// <summary>A cross in the middle of its button, as big as the button's letters.</summary>
    public class CrossIcon : VisualElement
    {
        public CrossIcon()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            Vector2 c = contentRect.center;
            float a = resolvedStyle.fontSize * .34f;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = resolvedStyle.fontSize * .14f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-a, -a));
            p.LineTo(c + new Vector2(a, a));
            p.MoveTo(c + new Vector2(a, -a));
            p.LineTo(c + new Vector2(-a, a));
            p.Stroke();
        }
    }

    /// <summary>An arrow that turns back.</summary>
    public class BackIcon : VisualElement
    {
        public BackIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("back-icon");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var box = contentRect;
            float u = box.height / 24;
            Vector2 At(float x, float y) => new(box.x + x * u, box.y + y * u);
            p.strokeColor = p.fillColor = resolvedStyle.color;
            p.lineWidth = 3 * u;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(At(6, 19));
            p.LineTo(At(14.5f, 19));
            p.Arc(At(14.5f, 13.5f), 5.5f * u, 90, -90, ArcDirection.CounterClockwise);
            p.LineTo(At(9, 8));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(At(2, 8));
            p.LineTo(At(9.5f, 2.5f));
            p.LineTo(At(9.5f, 13.5f));
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>An arrow to the right.</summary>
    public class GoIcon : VisualElement
    {
        public GoIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("go-icon");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var r = contentRect;
                float y = r.center.y, h = r.height;
                p.strokeColor = p.fillColor = resolvedStyle.color;
                p.lineWidth = h * .2f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.x + h * .12f, y));
                p.LineTo(new Vector2(r.xMax - h * .5f, y));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMax, y));
                p.LineTo(new Vector2(r.xMax - h * .58f, r.y));
                p.LineTo(new Vector2(r.xMax - h * .58f, r.yMax));
                p.ClosePath();
                p.Fill();
            };
        }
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
