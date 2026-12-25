using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Drawing shared by everything on screen that shows a general.</summary>
    public static class FacePaint
    {
        /// <summary>Panel units per unit of the drawings the screens were designed with: those were 900 high, a panel is 1000.</summary>
        public const float K = 1000f / 900;
        /// <summary>How wide a portrait is around a round window of radius 1, and how far above its middle it starts.</summary>
        const float Width = 3.15f, Above = 1.685f, High = Width * 1.2f;

        public static void Disc(Painter2D p, Vector2 at, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(at, radius, 0, 360);
            p.ClosePath();
            p.Fill();
        }

        public static void Circle(Painter2D p, Vector2 at, float radius, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(at, radius, 0, 360);
            p.ClosePath();
            p.Stroke();
        }

        /// <summary>One star more than the rank, in a row around this place.</summary>
        public static void Stars(Painter2D p, Vector2 middle, int rank, float size)
        {
            for (int i = 0; i <= rank; i++) Star(p, middle + new Vector2((i - rank / 2f) * size * 2.1f, 0), size);
        }

        public static void Star(Painter2D p, Vector2 at, float size, Color? fill = null)
        {
            p.BeginPath();
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5, r = k % 2 == 1 ? size * .44f : size;
                var corner = at + new Vector2(Mathf.Sin(a) * r, -Mathf.Cos(a) * r);
                if (k == 0) p.MoveTo(corner); else p.LineTo(corner);
            }
            p.ClosePath();
            p.lineJoin = LineJoin.Round;
            p.lineWidth = 3 * K;
            p.strokeColor = new Color(.08f, .094f, .1f);
            p.Stroke();
            p.fillColor = fill ?? GeneralText.Gold;
            p.Fill();
        }

        /// <summary>The round window: what is behind the head, then the old and the new face.</summary>
        public static void Window(MeshGenerationContext context, GameArt art, Vector2 at, float radius, GeneralKind kind, Look look, bool grey)
        {
            Color top = GeneralText.Top(kind), bottom = GeneralText.Bottom(kind);
            if (grey) (top, bottom) = (Grey(top), Grey(bottom));
            Fan(context, null, at, radius, d => (Color.Lerp(top, bottom, d.y * .5f + .5f), Vector2.zero));
            void Face(Mood mood, float alpha)
            {
                var cell = GameArt.FaceCell(kind, mood, grey);
                Fan(context, art.Generals, at, radius, d => (new Color(1, 1, 1, alpha), cell.min + Vector2.Scale(cell.size, new Vector2(d.x / Width + .5f, 1 - (d.y + Above) / High))));
            }
            if (look.Blend < 1) Face(look.From, 1);
            if (look.Blend > 0) Face(look.To, look.Blend);
        }

        static Color Grey(Color c)
        {
            float v = (c.r * .2126f + c.g * .7152f + c.b * .0722f) * .6f;
            return new Color(v, v, v);
        }

        /// <param name="vertex">Colour and place in the picture for a corner, given in radii from the middle.</param>
        static void Fan(MeshGenerationContext context, Texture texture, Vector2 at, float radius, System.Func<Vector2, (Color, Vector2)> vertex)
        {
            const int n = 48;
            var mesh = context.Allocate(n + 1, n * 3, texture);
            void Put(Vector2 d)
            {
                var (color, uv) = vertex(d);
                var p = at + d * radius;
                mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = color, uv = uv });
            }
            Put(Vector2.zero);
            for (int i = 0; i < n; i++) Put(new Vector2(Mathf.Cos(i * 2 * Mathf.PI / n), Mathf.Sin(i * 2 * Mathf.PI / n)));
            for (int i = 0; i < n; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)((i + 1) % n + 1));
            }
        }

        /// <summary>A rectangle with a colour in each corner: upper left, upper right, lower right, lower left.</summary>
        public static void Quad(MeshGenerationContext context, Rect r, Color a, Color b, Color c, Color d, Texture texture = null, Rect uv = default)
        {
            var mesh = context.Allocate(4, 6, texture);
            void Put(float x, float y, Color color, float u, float v) =>
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color, uv = new Vector2(u, v) });
            Put(r.xMin, r.yMin, a, uv.xMin, uv.yMax);
            Put(r.xMax, r.yMin, b, uv.xMax, uv.yMax);
            Put(r.xMax, r.yMax, c, uv.xMax, uv.yMin);
            Put(r.xMin, r.yMax, d, uv.xMin, uv.yMin);
            foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex(i);
        }
    }

    /// <summary>A general in a round window with a ring, drawn around the middle of the element whatever its size.</summary>
    public class GeneralFace : VisualElement
    {
        readonly GameArt art;
        GeneralKind kind;
        Look look;
        float radius;
        int rank = -1;
        bool grey;
        Color ring = GeneralText.Own;

        /// <summary>Radius of a star and how far below the window they hang.</summary>
        public float StarSize = 8 * FacePaint.K, StarDrop = 3 * FacePaint.K;

        public GeneralFace(GameArt art)
        {
            this.art = art;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="rank">-1 shows no stars.</param>
        public void Set(GeneralKind kind, Look look, float radius, int rank, bool grey = false)
        {
            if (this.kind == kind && this.look.Same(look) && this.radius == radius && this.rank == rank && this.grey == grey) return;
            (this.kind, this.look, this.radius, this.rank, this.grey) = (kind, look, radius, rank, grey);
            ring = grey ? GeneralText.Hurt : GeneralText.Own;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (radius <= 0) return;
            const float k = FacePaint.K;
            var p = context.painter2D;
            var at = contentRect.center;
            FacePaint.Disc(p, at, radius + 4 * k, GeneralText.Dark);
            FacePaint.Disc(p, at, radius + 2 * k, ring);
            FacePaint.Window(context, art, at, radius, kind, look, grey);
            // Covers the edge of the picture, which is not smooth.
            FacePaint.Circle(p, at, radius + .5f * k, 3 * k, ring);
            if (rank >= 0) FacePaint.Stars(p, at + new Vector2(0, radius + StarDrop), rank, StarSize);
        }
    }

    /// <summary>A general from the chest up on a card.</summary>
    public class GeneralPicture : VisualElement
    {
        readonly GameArt art;
        readonly GeneralKind kind;
        Look look = new(Mood.Calm);

        public GeneralPicture(GameArt art, GeneralKind kind)
        {
            (this.art, this.kind) = (art, kind);
            pickingMode = PickingMode.Ignore;
            style.overflow = Overflow.Hidden;
            generateVisualContent += Draw;
        }

        public void Set(Look next)
        {
            if (look.Same(next)) return;
            look = next;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width <= 0) return;
            Color top = GeneralText.Top(kind), bottom = GeneralText.Bottom(kind);
            FacePaint.Quad(context, r, top, top, bottom, bottom);
            Glow(context, new Vector2(r.center.x, r.yMin + r.height * .35f), r.width * .7f);
            float w = r.width * 1.12f, h = w * 1.2f;
            var place = new Rect(r.center.x - w / 2, r.yMax - h + 14 * FacePaint.K, w, h);
            void Face(Mood mood, float alpha)
            {
                var c = new Color(1, 1, 1, alpha);
                FacePaint.Quad(context, place, c, c, c, c, art.Generals, GameArt.FaceCell(kind, mood, false));
            }
            if (look.Blend < 1) Face(look.From, 1);
            if (look.Blend > 0) Face(look.To, look.Blend);
        }

        /// <summary>Warm light behind the head.</summary>
        static void Glow(MeshGenerationContext context, Vector2 at, float radius)
        {
            const int n = 40;
            var mesh = context.Allocate(n + 1, n * 3);
            void Put(Vector2 p, float alpha) => mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = new Color(1, .925f, .745f, alpha) });
            Put(at, .34f);
            for (int i = 0; i < n; i++) Put(at + new Vector2(Mathf.Cos(i * 2 * Mathf.PI / n), Mathf.Sin(i * 2 * Mathf.PI / n)) * radius, 0);
            for (int i = 0; i < n; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)((i + 1) % n + 1));
            }
        }
    }
}
