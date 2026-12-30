using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Shows where north is while the map is turned; a tap turns it back.</summary>
    public class Compass : Button
    {
        static readonly Color Gold = new(.94f, .745f, .275f), Dark = new(.08f, .1f, .11f, .92f), Tick = new(.78f, .745f, .63f), Red = new(.84f, .2f, .157f), White = new(.88f, .87f, .82f);
        readonly Label north;
        float angle;

        public Compass(Action home) : base(home)
        {
            AddToClassList("compass");
            north = new Label("K") { pickingMode = PickingMode.Ignore };
            north.AddToClassList("compass-north");
            Add(north);
            generateVisualContent += Draw;
            style.display = DisplayStyle.None;
        }

        /// <param name="degrees">The turn of the camera, against the clock.</param>
        public void Show(float degrees)
        {
            var display = degrees == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (style.display != display) style.display = display;
            if (degrees == angle || degrees == 0) return;
            angle = degrees;
            var at = Way(0) * 49;
            north.style.left = 65 + at.x - 17;
            north.style.top = 65 + at.y - 17;
            MarkDirtyRepaint();
        }

        /// <summary>A direction on the map, clockwise from north, on the panel.</summary>
        Vector2 Way(float degrees)
        {
            float t = (degrees + angle) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(t), -Mathf.Cos(t));
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var c = new Vector2(65, 65);
            const float r = 50;
            p.fillColor = Dark;
            p.strokeColor = Gold;
            p.lineWidth = 4;
            p.BeginPath();
            p.Arc(c, r, 0, 360);
            p.Fill();
            p.Stroke();
            p.strokeColor = Tick;
            for (int i = 0; i < 12; i++)
            {
                var way = Way(i * 30);
                p.lineWidth = i % 3 == 0 ? 4 : 2;
                p.BeginPath();
                p.MoveTo(c + way * (r * .84f));
                p.LineTo(c + way * (r * (i % 3 == 0 ? .68f : .74f)));
                p.Stroke();
            }
            Needle(0, Red);
            Needle(180, White);
            void Needle(float to, Color color)
            {
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(c + Way(to) * (r * .58f));
                p.LineTo(c + Way(90) * (r * .18f));
                p.LineTo(c + Way(270) * (r * .18f));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
