using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>What the player is told about the order under the finger, and the colours that say so.</summary>
    public enum OrderLook { Go, Win, Risky, Lose, None }

    /// <summary>The thick arrow that follows the finger, and the light on the province it points at.</summary>
    public class OrderArrow
    {
        static readonly Color[] Bright = { new(.35f, .72f, .94f), new(.50f, .82f, .29f), new(1f, .79f, .24f), new(1f, .31f, .22f), new(.66f, .68f, .69f) };
        static readonly Color[] Dark = { new(.07f, .25f, .37f), new(.17f, .33f, .09f), new(.42f, .29f, .03f), new(.42f, .07f, .04f), new(.2f, .22f, .23f) };
        const int Order = MapDraw.OrderText + 14, Bends = 90;
        const float Start = 26, Head = 44, HeadWidth = 31, Shortest = 46, Corner = 70, FadeSeconds = 1.5f, BackSeconds = .28f, Speed = 70;

        readonly MapData data;
        readonly MeshFilter filter, fill, line;
        readonly Material material, fillMaterial, lineMaterial, ringMaterial;
        readonly Transform ring;
        readonly List<Vector2> way = new(), curve = new();
        readonly List<float> along = new();
        readonly List<Vector3> verts = new(), uvs = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();
        OrderLook look;
        int lit = -1;
        float gone = -1;
        bool back;

        public static Color ColorOf(OrderLook look) => Bright[(int)look];

        public OrderArrow(MapDraw draw, GameArt art, MapData data, Transform parent)
        {
            this.data = data;
            material = art.ArrowMaterial();
            filter = draw.Add("Emir oku", new Mesh { name = "Emir oku" }, material, Order, parent);
            fill = draw.Add("Emir hedefi", null, fillMaterial = draw.Fill(Color.clear, 0, 0), MapDraw.OrderSelect, parent);
            line = draw.Add("Emir hedefi çizgisi", null, lineMaterial = draw.Line(Color.white, .015f, 3.4f), MapDraw.OrderSelect + 1, parent);
            ring = draw.Add("Emir halkası", MapFlights.Circle(.36f), ringMaterial = draw.Line(Color.white, .02f, 2.8f), Order - 1, parent).transform;
            ring.gameObject.SetActive(false);
            filter.gameObject.SetActive(false);
        }

        /// <summary>Points the arrow along these places, in map units.</summary>
        public void Point(IReadOnlyList<Vector2> along, OrderLook look)
        {
            way.Clear();
            way.AddRange(along);
            this.look = look;
            gone = -1;
        }

        /// <summary>Lights up a province and rings a place; -1 and null for none.</summary>
        public void Aim(int province, Vector2? at, OrderLook look)
        {
            ring.gameObject.SetActive(at != null);
            if (at is { } p) ring.localPosition = p;
            var color = Bright[(int)look];
            lineMaterial.color = ringMaterial.color = color;
            lineMaterial.SetColor("_FadeColor", color);
            ringMaterial.SetColor("_FadeColor", color);
            color.a = .24f + .08f * Mathf.Sin(Time.unscaledTime * 6);
            fillMaterial.color = color;
            if (province == lit) return;
            lit = province;
            if (fill.sharedMesh) Object.Destroy(fill.sharedMesh);
            if (line.sharedMesh) Object.Destroy(line.sharedMesh);
            fill.sharedMesh = line.sharedMesh = null;
            if (province < 0) return;
            var shape = data.provinces[province];
            fill.sharedMesh = MapMeshes.Fill("Emir hedefi", shape.verts, shape.tris);
            var strip = new StripBuilder();
            foreach (var edge in shape.rings) strip.Add(edge.p, -1, 1, true);
            line.sharedMesh = strip.Build("Emir hedefi çizgisi");
        }

        /// <summary>The finger is up: an order that is given fades, one that is not springs back.</summary>
        public void Leave(bool given)
        {
            Aim(-1, null, look);
            gone = Time.unscaledTime;
            back = !given;
        }

        public void Hide()
        {
            Aim(-1, null, look);
            way.Clear();
        }

        public void Tick(float zoom)
        {
            float point = zoom / 450, left = 1, reach = 1;
            if (gone >= 0)
            {
                left = 1 - (Time.unscaledTime - gone) / (back ? BackSeconds : FadeSeconds);
                if (back) reach = left * left;
                if (left <= 0) way.Clear();
            }
            bool show = way.Count > 1 && Build(point, reach);
            if (filter.gameObject.activeSelf != show) filter.gameObject.SetActive(show);
            if (!show) return;
            material.SetFloat("_Alpha", Mathf.Clamp01(left * (back ? 1 : 1.4f)));
            material.SetFloat("_Shift", Mathf.Repeat(Time.unscaledTime * Speed, 34));
        }

        /// <summary>A round line through all places; with only two it bows upwards.</summary>
        void Bend(float point)
        {
            curve.Clear();
            // A corner right before the tip would only make a hook of it.
            while (way.Count > 2 && Vector2.Distance(way[^2], way[^1]) < Corner * point) way.RemoveAt(way.Count - 2);
            if (way.Count == 2)
            {
                Vector2 a = way[0], c = way[1], b = (a + c) / 2 + MapTurn.Out(new Vector2(0, (c - a).magnitude * .26f));
                for (int i = 0; i <= 32; i++) { float t = i / 32f; curve.Add(Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t)); }
                return;
            }
            int parts = Mathf.Clamp(Bends / (way.Count - 1), 3, 18);
            for (int i = 0; i < way.Count - 1; i++)
            {
                Vector2 a = way[Mathf.Max(0, i - 1)], b = way[i], c = way[i + 1], d = way[Mathf.Min(way.Count - 1, i + 2)];
                for (int k = 0; k < parts; k++)
                {
                    float t = (float)k / parts;
                    curve.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t)));
                }
            }
            curve.Add(way[^1]);
        }

        bool Build(float point, float reach)
        {
            Bend(point);
            along.Clear();
            along.Add(0);
            for (int i = 1; i < curve.Count; i++) along.Add(along[i - 1] + Vector2.Distance(curve[i], curve[i - 1]) / point);
            float length = along[^1] * reach;
            if (length < Shortest) return false;
            verts.Clear();
            uvs.Clear();
            colors.Clear();
            tris.Clear();
            var shadow = new Color(0, 0, 0, .34f);
            var rim = new Color(.08f, .095f, .1f).linear;
            Layer(length, 3, point, MapTurn.Out(new Vector2(7, -13) * point), shadow, shadow, 0);
            Layer(length, 3.5f, point, Vector2.zero, rim, rim, 0);
            Layer(length, 0, point, Vector2.zero, Dark[(int)look].linear, Bright[(int)look].linear, look == OrderLook.None ? 0 : 1);
            var mesh = filter.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            return true;
        }

        void Layer(float length, float wider, float point, Vector2 shift, Color from, Color to, float chevrons)
        {
            float head = Mathf.Min(Head, length * .45f), end = length - head;
            void Add(Vector2 at, float far, float side, float strength)
            {
                verts.Add(at + shift);
                uvs.Add(new Vector3(far, side, strength));
                colors.Add(Color.Lerp(from, to, far / length / .55f));
            }
            int first = verts.Count, count = Mathf.Max(2, Mathf.CeilToInt((end - Start) / 8) + 1);
            for (int i = 0; i < count; i++)
            {
                float s = Mathf.Lerp(Mathf.Min(Start, end) - (wider > 0 ? wider : 0), end, (float)i / (count - 1));
                At(s, out var at, out var way);
                var out_ = new Vector2(-way.y, way.x) * ((7 + 9 * Mathf.Clamp01(s / end) + wider) * point);
                // The middle line keeps the chevrons pointed.
                Add(at + out_, s, 1, chevrons);
                Add(at, s, 0, chevrons);
                Add(at - out_, s, -1, chevrons);
                if (i == 0) continue;
                int b = first + i * 3, a = b - 3;
                Quad(a, a + 1, b, b + 1);
                Quad(a + 1, a + 2, b + 1, b + 2);
            }
            At(end, out var neck, out _);
            At(length, out var tip, out _);
            var ahead = (tip - neck).normalized;
            var across = new Vector2(-ahead.y, ahead.x) * ((HeadWidth * head / Head + wider * 1.5f) * point);
            int h = verts.Count;
            Add(neck + across - ahead * ((5 + wider) * point), end, 0, 0);
            Add(tip + ahead * (wider * 1.7f * point), length, 0, 0);
            Add(neck - across - ahead * ((5 + wider) * point), end, 0, 0);
            tris.Add(h);
            tris.Add(h + 1);
            tris.Add(h + 2);
        }

        void Quad(int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(b); tris.Add(c); tris.Add(d);
        }

        void At(float s, out Vector2 at, out Vector2 way)
        {
            int i = 1;
            while (i < curve.Count - 1 && along[i] < s) i++;
            float step = along[i] - along[i - 1];
            at = Vector2.LerpUnclamped(curve[i - 1], curve[i], step > 0 ? Mathf.Clamp01((s - along[i - 1]) / step) : 0);
            way = (curve[i] - curve[i - 1]).normalized;
        }
    }
}
