using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Small map that shows one country lit up among its neighbours.</summary>
    public class CountryMap : VisualElement
    {
        const float Margin = 1.35f;

        readonly MapData data;
        readonly Color[] colors;
        readonly Rect[] bounds;
        int country = -1;
        Rect view;

        public CountryMap(MapData data)
        {
            this.data = data;
            pickingMode = PickingMode.Ignore;
            AddToClassList("country-map");
            colors = System.Array.ConvertAll(data.countries, c => ColorUtility.TryParseHtmlString(c.color, out var color) ? color : Color.grey);
            bounds = System.Array.ConvertAll(data.provinces, p =>
            {
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = -min;
                for (int i = 0; i < p.verts.Length; i += 2)
                {
                    min = Vector2.Min(min, new Vector2(p.verts[i], p.verts[i + 1]));
                    max = Vector2.Max(max, new Vector2(p.verts[i], p.verts[i + 1]));
                }
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            });
            generateVisualContent += Draw;
        }

        public void Show(int index)
        {
            country = index;
            bool first = true;
            for (int i = 0; i < bounds.Length; i++)
            {
                if (data.provinces[i].country != index) continue;
                view = first ? bounds[i] : Rect.MinMaxRect(Mathf.Min(view.xMin, bounds[i].xMin), Mathf.Min(view.yMin, bounds[i].yMin), Mathf.Max(view.xMax, bounds[i].xMax), Mathf.Max(view.yMax, bounds[i].yMax));
                first = false;
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (country < 0) return;
            var area = contentRect;
            float scale = Mathf.Min(area.width / view.width, area.height / view.height) / Margin;
            Vector2 Map(float x, float y) => area.center + new Vector2(x - view.center.x, view.center.y - y) * scale;
            var seen = new Rect(Vector2.zero, area.size / scale) { center = view.center };

            for (int i = 0; i < bounds.Length; i++)
            {
                if (!bounds[i].Overlaps(seen)) continue;
                var p = data.provinces[i];
                Color32 color = p.country == country ? colors[p.country] : Side.Unknown.Land(colors[p.country]) * 1.2f;
                color.a = 255;
                var mesh = context.Allocate(p.verts.Length / 2, p.tris.Length);
                for (int v = 0; v < p.verts.Length; v += 2)
                {
                    var at = Map(p.verts[v], p.verts[v + 1]);
                    mesh.SetNextVertex(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = color });
                }
                foreach (int t in p.tris) mesh.SetNextIndex((ushort)t);
            }

            var pen = context.painter2D;
            foreach (var b in data.borders)
            {
                bool mine = b.a >= 0 && data.provinces[b.a].country == country, theirs = b.b >= 0 && data.provinces[b.b].country == country;
                if (!mine && !theirs) continue;
                bool edge = mine != theirs;
                pen.strokeColor = edge ? Side.Own.Bright() : new Color(0, 0, 0, .45f);
                pen.lineWidth = edge ? 2.5f : 1.2f;
                pen.BeginPath();
                pen.MoveTo(Map(b.p[0], b.p[1]));
                for (int k = 2; k < b.p.Length; k += 2) pen.LineTo(Map(b.p[k], b.p[k + 1]));
                pen.Stroke();
            }
            foreach (var p in data.provinces)
            {
                if (p.country != country) continue;
                pen.fillColor = p.capital ? Side.Own.Bright() : new Color(1, 1, 1, .8f);
                pen.BeginPath();
                pen.Arc(Map(p.x, p.y), p.capital ? 7 : 3.5f, 0, 360);
                pen.Fill();
            }
        }
    }
}
