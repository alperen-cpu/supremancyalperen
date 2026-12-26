using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>A picture of the map with every province in the colour of its owner, and flags or icons pinned on it.</summary>
    public class OwnerMap : VisualElement
    {
        static readonly Color32 Sea = new Color32(11, 26, 39, 255), Abroad = new Color32(24, 30, 32, 255);

        readonly MapData data;
        readonly Color[] colors;
        readonly List<(VisualElement pin, Vector2 at)> pins = new List<(VisualElement, Vector2)>();
        Func<int, int> ownerOf;
        Vector2 middle;
        float span;

        /// <summary>Countries shown in their colour; the others lie in the dark.</summary>
        public Func<int, bool> Bright;
        /// <summary>Another colour for a province, or null for the one of its owner.</summary>
        public Func<int, Color?> Shade;
        /// <summary>Red arrows over the land.</summary>
        public (Vector2 from, Vector2 to)[] Arrows;
        /// <summary>A province has been tapped.</summary>
        public Action<int> Tapped;

        public OwnerMap(MapData data)
        {
            this.data = data;
            AddToClassList("owner-map");
            pickingMode = PickingMode.Ignore;
            Bright = c => data.countries[c].playable;
            ownerOf = p => data.provinces[p].country;
            colors = Array.ConvertAll(data.countries, c => ColorUtility.TryParseHtmlString(c.color, out var color) ? color : Color.grey);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            RegisterCallback<ClickEvent>(e =>
            {
                int p = At(e.localPosition);
                if (p >= 0) Tapped?.Invoke(p);
            });
        }

        /// <param name="span">Map units across the shorter side.</param>
        public OwnerMap Look(Vector2 middle, float span)
        {
            (this.middle, this.span) = (middle, span);
            Arrange();
            MarkDirtyRepaint();
            return this;
        }

        public OwnerMap Own(Func<int, int> owner)
        {
            ownerOf = owner;
            MarkDirtyRepaint();
            return this;
        }

        public void Pin(VisualElement pin, Vector2 at)
        {
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.AddToClassList("map-pin");
            holder.Add(pin);
            Add(holder);
            pins.Add((holder, at));
            Arrange();
        }

        public void ClearPins()
        {
            foreach (var (pin, _) in pins) pin.RemoveFromHierarchy();
            pins.Clear();
        }

        float Scale => Mathf.Min(contentRect.width, contentRect.height) / span;
        Vector2 Place(float x, float y) => contentRect.center + new Vector2(x - middle.x, middle.y - y) * Scale;

        void Arrange()
        {
            if (span <= 0 || float.IsNaN(contentRect.width)) return;
            foreach (var (pin, at) in pins)
            {
                var p = Place(at.x, at.y);
                pin.style.left = p.x;
                pin.style.top = p.y;
            }
        }

        int At(Vector2 local)
        {
            var p = middle + new Vector2(local.x - contentRect.center.x, contentRect.center.y - local.y) / Scale;
            for (int i = 0; i < data.provinces.Length; i++)
            {
                var v = data.provinces[i].verts;
                var t = data.provinces[i].tris;
                for (int k = 0; k < t.Length; k += 3)
                    if (Inside(p, Corner(v, t[k]), Corner(v, t[k + 1]), Corner(v, t[k + 2]))) return i;
            }
            return -1;
        }

        static Vector2 Corner(float[] v, int i) => new Vector2(v[i * 2], v[i * 2 + 1]);

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float Turn(Vector2 u, Vector2 v) => (v.x - u.x) * (p.y - u.y) - (v.y - u.y) * (p.x - u.x);
            float x = Turn(a, b), y = Turn(b, c), z = Turn(c, a);
            return x >= 0 && y >= 0 && z >= 0 || x <= 0 && y <= 0 && z <= 0;
        }

        void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            if (span <= 0 || area.width < 1 || area.height < 1) return;
            var back = context.Allocate(4, 6);
            void Corner(float x, float y) => back.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = Sea });
            Corner(area.xMin, area.yMin);
            Corner(area.xMax, area.yMin);
            Corner(area.xMax, area.yMax);
            Corner(area.xMin, area.yMax);
            foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) back.SetNextIndex(i);

            var seen = new Rect(Vector2.zero, area.size / Scale) { center = middle };
            Fill(context, data.backVerts, data.backTris, Abroad, seen);
            for (int i = 0; i < data.provinces.Length; i++)
            {
                int owner = ownerOf(i);
                Color color = Shade?.Invoke(i) is { } other ? other : Bright(owner) ? colors[owner] : Side.Unknown.Land(colors[owner]) * 1.25f;
                color.a = 1;
                Fill(context, data.provinces[i].verts, data.provinces[i].tris, color, seen);
            }
            var pen = context.painter2D;
            foreach (var b in data.borders)
            {
                if (b.a < 0 || b.b < -1 || !seen.Overlaps(Bounds(b.p))) continue;
                bool edge = b.b < 0 || ownerOf(b.a) != ownerOf(b.b);
                pen.strokeColor = new Color(0, 0, 0, edge ? .75f : .3f);
                pen.lineWidth = edge ? 2.2f : 1.1f;
                pen.BeginPath();
                pen.MoveTo(Place(b.p[0], b.p[1]));
                for (int k = 2; k < b.p.Length; k += 2) pen.LineTo(Place(b.p[k], b.p[k + 1]));
                pen.Stroke();
            }
            if (Arrows != null) foreach (var (from, to) in Arrows) Arrow(pen, Place(from.x, from.y), Place(to.x, to.y));
        }

        void Arrow(Painter2D pen, Vector2 from, Vector2 to)
        {
            pen.strokeColor = new Color32(255, 122, 92, 255);
            pen.lineWidth = Scale * .5f;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            var way = to - from;
            var bend = (from + to) / 2 + new Vector2(way.y, -way.x) * .18f;
            pen.BeginPath();
            pen.MoveTo(from);
            pen.QuadraticCurveTo(bend, to);
            pen.Stroke();
            float angle = Mathf.Atan2(to.y - bend.y, to.x - bend.x), size = Scale * 1.6f;
            Vector2 Barb(float turn) => to - size * new Vector2(Mathf.Cos(angle + turn), Mathf.Sin(angle + turn));
            pen.BeginPath();
            pen.MoveTo(Barb(-.45f));
            pen.LineTo(to);
            pen.LineTo(Barb(.45f));
            pen.Stroke();
        }

        void Fill(MeshGenerationContext context, float[] verts, int[] tris, Color32 color, Rect seen)
        {
            if (tris == null || tris.Length == 0 || !seen.Overlaps(Bounds(verts))) return;
            var mesh = context.Allocate(verts.Length / 2, tris.Length);
            for (int v = 0; v < verts.Length; v += 2)
            {
                var at = Place(verts[v], verts[v + 1]);
                mesh.SetNextVertex(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = color });
            }
            foreach (int t in tris) mesh.SetNextIndex((ushort)t);
        }

        static readonly Dictionary<float[], Rect> bounds = new Dictionary<float[], Rect>();

        static Rect Bounds(float[] points)
        {
            if (bounds.TryGetValue(points, out var known)) return known;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            for (int i = 0; i < points.Length; i += 2)
            {
                var p = new Vector2(points[i], points[i + 1]);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return bounds[points] = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => bounds.Clear();
    }
}
