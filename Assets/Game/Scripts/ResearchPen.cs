using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>
    /// Draws like on a sheet of paper, in the points the research screen was designed with. Words cannot be painted, they are labels:
    /// the same drawing runs once without a context to place them and once with it to paint the rest.
    /// </summary>
    public class ResearchPen
    {
        public static readonly Color Gold = GeneralText.Hex(0xffd668), Plain = GeneralText.Hex(0xece6d2), Soft = GeneralText.Hex(0xc9c7bb), Old = GeneralText.Hex(0x8f9693), Warm = GeneralText.Hex(0xeec468), Night = new(.04f, .05f, .055f, .9f);

        readonly GameArt art;
        readonly VisualElement sheet;
        readonly List<Label> labels = new();
        MeshGenerationContext context;
        Painter2D painter;
        int used;

        public float Alpha = 1;

        public ResearchPen(GameArt art, VisualElement sheet) => (this.art, this.sheet) = (art, sheet);

        bool Painting => context != null;

        public void Words()
        {
            context = null;
            used = 0;
            Alpha = 1;
        }

        public void WordsDone()
        {
            for (int i = used; i < labels.Count; i++) UiParts.Show(labels[i], false);
        }

        public void Paint(MeshGenerationContext c)
        {
            (context, painter) = (c, c.painter2D);
            Alpha = 1;
        }

        Color Fade(Color c)
        {
            c.a *= Alpha;
            return c;
        }

        /// <summary>A word around this place; <paramref name="align"/> is -1 when it begins there and 1 when it ends there.</summary>
        public void Text(string text, float x, float y, float size, Color color, int align = 0)
        {
            if (Painting) return;
            if (used == labels.Count) labels.Add(Word(sheet, "", 0, 0, size, color));
            var label = labels[used++];
            UiParts.Show(label, true);
            if (label.text != text) label.text = text;
            Put(label, x, y, size, align);
            label.style.color = Fade(color);
        }

        const float Wide = 700;

        public static Label Word(VisualElement parent, string text, float x, float y, float size, Color color, int align = 0)
        {
            var label = UiParts.Text(parent, text, "research-word");
            label.style.color = color;
            label.style.width = Wide;
            Put(label, x, y, size, align);
            return label;
        }

        public static void Put(Label label, float x, float y, float size, int align = 0)
        {
            label.style.fontSize = size;
            label.style.height = size * 1.4f;
            label.style.left = x - (align + 1) * Wide / 2;
            label.style.top = y - size * .72f;
            label.style.unityTextAlign = align < 0 ? TextAnchor.MiddleLeft : align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
        }

        public void Picture(Icon icon, float x, float y, float size, bool turned = false) => Picture(art.Of(icon), x, y, size, turned);

        public void Picture(Sprite sprite, float x, float y, float size, bool turned = false) => Sprite(sprite, new Rect(x - size / 2, y - size / 2, size, size), Color.white, turned);

        /// <summary>Something that stands on this place, at this many points per point of the picture.</summary>
        public void Stand(Sprite sprite, float x, float y, float scale, Color tint)
        {
            Rect r = sprite.rect;
            Sprite(sprite, new Rect(x - sprite.pivot.x * scale, y - (r.height - sprite.pivot.y) * scale, r.width * scale, r.height * scale), tint);
        }

        /// <summary>The same with the middle of the picture here.</summary>
        public void Whole(Sprite sprite, float x, float y, float scale)
        {
            Vector2 size = sprite.rect.size * scale;
            Sprite(sprite, new Rect(new Vector2(x, y) - size / 2, size), Color.white);
        }

        public void Flag(int country, float x, float y, float width) => Sprite(art.Flag(country), new Rect(x, y, width, width * .75f), Color.white);

        void Sprite(Sprite sprite, Rect at, Color tint, bool turned = false)
        {
            if (!Painting) return;
            Rect r = sprite.rect;
            var t = sprite.texture;
            var uv = new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height);
            if (turned) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
            var c = Fade(tint);
            FacePaint.Quad(context, at, c, c, c, c, t, uv);
        }

        public void Quad(Rect r, Color top, Color bottom, Texture texture = null)
        {
            if (!Painting) return;
            (top, bottom) = (Fade(top), Fade(bottom));
            FacePaint.Quad(context, r, top, top, bottom, bottom, texture, new Rect(0, 0, 1, 1));
        }

        /// <summary>One colour running into the other from left to right.</summary>
        public void Side(Rect r, Color left, Color right)
        {
            if (!Painting) return;
            (left, right) = (Fade(left), Fade(right));
            FacePaint.Quad(context, r, left, right, right, left);
        }

        /// <summary>A photo that fills the place, cut where it is too wide or too high.</summary>
        public void Photo(Texture2D photo, Rect r, float light)
        {
            if (!Painting) return;
            float wide = r.width / r.height * photo.height / photo.width;
            var uv = wide < 1 ? new Rect((1 - wide) / 2, 0, wide, 1) : new Rect(0, (1 - 1 / wide) / 2, 1, 1 / wide);
            var c = Fade(new Color(light, light, light));
            FacePaint.Quad(context, r, c, c, c, c, photo, uv);
        }

        /// <summary>Full in the middle, half a way out and nothing at the edge.</summary>
        public void Hollow(float x, float y, float radius, Color color) => Rings(x, y, radius * .46f, radius, color, color, 1, .6f);

        /// <summary>A round body with light from the upper left.</summary>
        public void Ball(float x, float y, float radius, Color light, Color dark)
        {
            if (!Painting) return;
            const int n = 48;
            var mesh = context.Allocate(n + 1, n * 3);
            mesh.SetNextVertex(new Vertex { position = new Vector3(x - radius * .2f, y - radius * .4f, Vertex.nearZ), tint = Fade(light) });
            for (int i = 0; i < n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                mesh.SetNextVertex(new Vertex { position = new Vector3(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius, Vertex.nearZ), tint = Fade(dark) });
            }
            Fan(mesh, n);
        }

        /// <summary>A band that fades away to both sides.</summary>
        public void Band(Rect r, Color color, float strength)
        {
            if (!Painting) return;
            Color full = color, none = color;
            full.a = strength;
            none.a = 0;
            float side = r.width * .22f;
            FacePaint.Quad(context, new Rect(r.xMin, r.yMin, side, r.height), none, full, full, none);
            FacePaint.Quad(context, new Rect(r.xMin + side, r.yMin, r.width - 2 * side, r.height), full, full, full, full);
            FacePaint.Quad(context, new Rect(r.xMax - side, r.yMin, side, r.height), full, none, none, full);
        }

        static void Fan(MeshWriteData mesh, int n)
        {
            for (int i = 0; i < n; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)((i + 1) % n + 1));
            }
        }

        static readonly Color Ember = new(1, .745f, .353f);

        /// <summary>Light: nearly white in the middle, then its colour, then nothing.</summary>
        public void Glow(float x, float y, float radius, float strength, Color? color = null)
        {
            if (!Painting || strength <= 0 || radius <= 0) return;
            strength = Mathf.Min(1, strength);
            Rings(x, y, radius * .35f, radius, new Color(1, .965f, .84f), color ?? Ember, strength, .5f * strength);
        }

        /// <summary>A soft ball of one colour, for smoke and flames.</summary>
        public void Puff(float x, float y, float radius, float strength, Color color)
        {
            if (Painting && strength > 0 && radius > 0) Rings(x, y, radius * .45f, radius, color, color, Mathf.Min(1, strength), .62f * Mathf.Min(1, strength));
        }

        /// <summary>From the middle over a first ring to nothing at the second.</summary>
        void Rings(float x, float y, float first, float second, Color middle, Color color, float full, float part)
        {
            if (!Painting) return;
            const int n = 32;
            var mesh = context.Allocate(2 * n + 1, n * 9);
            void Put(float dx, float dy, Color tint, float a)
            {
                tint.a = a;
                mesh.SetNextVertex(new Vertex { position = new Vector3(x + dx, y + dy, Vertex.nearZ), tint = Fade(tint) });
            }
            Put(0, 0, middle, full);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2 * Mathf.PI / n, r = ring == 0 ? first : second;
                    Put(Mathf.Cos(a) * r, Mathf.Sin(a) * r, color, ring == 0 ? part : 0);
                }
            Fan(mesh, n);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                foreach (int v in new[] { 1 + i, 1 + n + i, 1 + n + j, 1 + i, 1 + n + j, 1 + j }) mesh.SetNextIndex((ushort)v);
            }
        }

        // ---- Lines and shapes ----

        void Outline(Rect r, float round)
        {
            round = Mathf.Min(round, r.width / 2, r.height / 2);
            painter.BeginPath();
            painter.MoveTo(new Vector2(r.xMin + round, r.yMin));
            painter.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), round);
            painter.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), round);
            painter.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), round);
            painter.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), round);
            painter.ClosePath();
        }

        public void Fill(Rect r, float round, Color color)
        {
            if (!Painting || r.width <= 0 || r.height <= 0) return;
            painter.fillColor = Fade(color);
            Outline(r, round);
            painter.Fill();
        }

        public void Frame(Rect r, float round, Color color, float width)
        {
            if (!Painting) return;
            Stroke(color, width);
            Outline(r, round);
            painter.Stroke();
        }

        void Stroke(Color color, float width, bool soft = false)
        {
            painter.strokeColor = Fade(color);
            painter.lineWidth = width;
            painter.lineCap = soft ? LineCap.Round : LineCap.Butt;
            painter.lineJoin = LineJoin.Round;
        }

        public void Line(Color color, float width, bool soft, params float[] xy)
        {
            if (!Painting) return;
            Stroke(color, width, soft);
            painter.BeginPath();
            painter.MoveTo(new Vector2(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) painter.LineTo(new Vector2(xy[i], xy[i + 1]));
            painter.Stroke();
        }

        /// <summary>A line of dashes as long as the gaps between them.</summary>
        public void Dashed(Color color, float width, float[] path, float dash)
        {
            if (!Painting) return;
            Stroke(color, width);
            painter.BeginPath();
            float gone = 0;
            for (int i = 0; i + 3 < path.Length; i += 2)
            {
                Vector2 a = new(path[i], path[i + 1]), b = new(path[i + 2], path[i + 3]);
                float length = Vector2.Distance(a, b);
                for (float at = 0; at < length;)
                {
                    float phase = Mathf.Repeat(gone + at, 2 * dash), step = Mathf.Min(length - at, Mathf.Max(.01f, (phase < dash ? dash : 2 * dash) - phase));
                    if (phase < dash)
                    {
                        painter.MoveTo(Vector2.Lerp(a, b, at / length));
                        painter.LineTo(Vector2.Lerp(a, b, (at + step) / length));
                    }
                    at += step;
                }
                gone += length;
            }
            painter.Stroke();
        }

        /// <summary>Everything between a path and a corner.</summary>
        public void Shape(Color color, float[] path, Vector2 corner)
        {
            if (!Painting) return;
            painter.fillColor = Fade(color);
            painter.BeginPath();
            painter.MoveTo(new Vector2(path[0], path[1]));
            for (int i = 2; i < path.Length; i += 2) painter.LineTo(new Vector2(path[i], path[i + 1]));
            painter.LineTo(corner);
            painter.ClosePath();
            painter.Fill();
        }

        /// <summary>A circle lying on the ground; filled when it has no width.</summary>
        public void Oval(float x, float y, float rx, float ry, float width, Color color, bool dashes = false)
        {
            if (!Painting) return;
            const int n = 64;
            var ring = new float[2 * n + 2];
            for (int i = 0; i <= n; i++) (ring[2 * i], ring[2 * i + 1]) = (x + Mathf.Cos(i * 2 * Mathf.PI / n) * rx, y + Mathf.Sin(i * 2 * Mathf.PI / n) * ry);
            if (width <= 0) Shape(color, ring, new Vector2(ring[0], ring[1]));
            else if (dashes) Dashed(color, width, ring, 9);
            else Line(color, width, false, ring);
        }

        public void Bar(Rect r, float share, Color color)
        {
            Fill(r, 4, GeneralText.Hex(0x080b0c));
            Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(share), r.height - 4), 3, color);
        }

        public void Disc(float x, float y, float radius, Color color)
        {
            if (!Painting || radius <= 0) return;
            FacePaint.Disc(painter, new Vector2(x, y), radius, Fade(color));
        }

        public void Ring(float x, float y, float radius, float width, Color color)
        {
            if (!Painting || width <= 0) return;
            FacePaint.Circle(painter, new Vector2(x, y), radius, width, Fade(color));
        }

        /// <param name="from">In degrees, clockwise from the right.</param>
        public void Arc(float x, float y, float radius, float width, Color color, float from, float to)
        {
            if (!Painting || to <= from) return;
            Stroke(color, width);
            painter.BeginPath();
            painter.Arc(new Vector2(x, y), radius, from, to);
            painter.Stroke();
        }

        public void Star(float x, float y, float size, Color color)
        {
            if (!Painting || size <= 0) return;
            FacePaint.Star(painter, new Vector2(x, y), size, Fade(color));
        }

        public void Lock(float x, float y, float s, Color c)
        {
            if (!Painting) return;
            Stroke(c, s * .16f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(x - s * .26f, y + s * .1f));
            painter.LineTo(new Vector2(x - s * .26f, y - s * .12f));
            painter.Arc(new Vector2(x, y - s * .12f), s * .26f, 180, 360);
            painter.LineTo(new Vector2(x + s * .26f, y + s * .1f));
            painter.Stroke();
            Fill(new Rect(x - s * .4f, y, s * .8f, s * .58f), s * .1f, c);
        }

        public void Tick(float x, float y, float s, Color c) => Line(c, s * .22f, true, x - s * .4f, y, x - s * .1f, y + s * .32f, x + s * .45f, y - s * .34f);

        /// <summary>The sign of research.</summary>
        public void Atom(float x, float y, float s, Color c)
        {
            if (!Painting) return;
            for (int i = 0; i < 3; i++)
            {
                Stroke(c, s * .09f);
                painter.BeginPath();
                float turn = i * Mathf.PI / 3, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                for (int k = 0; k < 28; k++)
                {
                    float a = k * 2 * Mathf.PI / 28, u = Mathf.Cos(a) * s * .52f, v = Mathf.Sin(a) * s * .2f;
                    var p = new Vector2(x + u * cos - v * sin, y + u * sin + v * cos);
                    if (k == 0) painter.MoveTo(p); else painter.LineTo(p);
                }
                painter.ClosePath();
                painter.Stroke();
            }
            Disc(x, y, s * .12f, c);
        }

        public void Clock(float x, float y, Color c, float radius)
        {
            float width = radius / 4;
            Ring(x, y, radius, width, c);
            Line(c, width, false, x, y - radius * .55f, x, y, x + radius * .45f, y + radius * .25f);
        }

        public static float Smooth(float t) => Mathf.SmoothStep(0, 1, t);

        public static float Rnd(float n)
        {
            float v = Mathf.Sin(n * 127.1f + 3.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }
    }
}
