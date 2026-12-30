using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Barrels in a gold ring: above the cities that win the war for oil, or beside those that have a refinery to bomb.</summary>
    public class OilMarks
    {
        const float Size = .11f, Least = .35f, Most = 1.5f, Beside = .68f, Farthest = 13;
        readonly Transform[] marks;
        readonly MeshRenderer[] rings;
        readonly Vector2[] cities;
        readonly int[] provinces;
        readonly Material gold, red;
        readonly World world;
        readonly bool beside;

        public int Viewer { get; set; } = -1;

        /// <param name="beside">Small ones beside the name, seen only from the middle heights; red while the refinery is damaged.</param>
        public OilMarks(int[] provinces, MapData data, MapDraw draw, GameArt art, Transform parent, World world, bool beside = false)
        {
            this.provinces = provinces;
            this.world = world;
            this.beside = beside;
            var disc = MapMeshes.Marker("Petrol", 28, .5f, 1f);
            gold = draw.Fill(new Color(.89f, .66f, .18f), 0, 0);
            red = draw.Fill(new Color(.9f, .25f, .14f), 0, 0);
            var dark = draw.Fill(new Color(.063f, .09f, .114f), 0, 0);
            marks = new Transform[provinces.Length];
            rings = new MeshRenderer[provinces.Length];
            cities = new Vector2[provinces.Length];
            for (int i = 0; i < provinces.Length; i++)
            {
                var p = data.provinces[provinces[i]];
                cities[i] = new Vector2(p.x, p.y);
                var root = marks[i] = new GameObject("Petrol " + p.name).transform;
                root.SetParent(parent, false);
                rings[i] = draw.Add("Halka", disc, gold, MapDraw.OrderText, root).GetComponent<MeshRenderer>();
                draw.Add("Zemin", disc, dark, MapDraw.OrderText + 1, root).transform.localScale = Vector3.one * .88f;
                art.Place(art.Of(Icon.Oil), root, Vector2.zero, .8f, MapDraw.OrderText + 2);
            }
        }

        /// <summary>About as large on the screen from every height, and always beside the name of the city.</summary>
        public void Tick(float zoom)
        {
            bool shown = !beside || zoom >= MapLabels.CloseFrom && zoom < Farthest;
            float size = Mathf.Clamp(zoom * (beside ? Beside : 1) * Size, Least, Most);
            var aside = beside ? new Vector2(zoom * .135f, -zoom * .035f) : Vector2.zero;
            for (int i = 0; i < marks.Length; i++)
            {
                if (marks[i].gameObject.activeSelf != shown) marks[i].gameObject.SetActive(shown);
                if (!shown) continue;
                marks[i].localScale = Vector3.one * size;
                marks[i].localPosition = MapTurn.In(cities[i]) + new Vector2(0, size * .95f) + aside;
                // Clear of the sign that something can be built.
                if (beside && world.OwnerOf(provinces[i]) == Viewer) marks[i].localPosition += new Vector3(zoom * .012f, zoom * .045f);
                var ring = world.DamageOf(provinces[i]) > 0 ? red : gold;
                if (rings[i].sharedMaterial != ring) rings[i].sharedMaterial = ring;
            }
        }

        /// <summary>The province whose mark is here, or -1.</summary>
        public int At(Vector2 point)
        {
            for (int i = 0; i < marks.Length; i++)
                if (marks[i].gameObject.activeSelf && Vector2.Distance(marks[i].localPosition, point) < marks[i].localScale.x * .6f) return provinces[i];
            return -1;
        }
    }
}
