using UnityEngine;

namespace Game
{
    /// <summary>Barrels in a gold ring above the cities that win the war for oil.</summary>
    public class OilMarks
    {
        const float Size = .11f, Least = .35f, Most = 1.5f;
        readonly Transform[] marks;
        readonly Vector2[] cities;

        public OilMarks(int[] provinces, MapData data, MapDraw draw, GameArt art, Transform parent)
        {
            var disc = MapMeshes.Marker("Petrol", 28, .5f, 1f);
            var gold = draw.Fill(new Color(.89f, .66f, .18f), 0, 0);
            var dark = draw.Fill(new Color(.063f, .09f, .114f), 0, 0);
            marks = new Transform[provinces.Length];
            cities = new Vector2[provinces.Length];
            for (int i = 0; i < provinces.Length; i++)
            {
                var p = data.provinces[provinces[i]];
                cities[i] = new Vector2(p.x, p.y);
                var root = marks[i] = new GameObject("Petrol " + p.name).transform;
                root.SetParent(parent, false);
                draw.Add("Halka", disc, gold, MapDraw.OrderText, root);
                draw.Add("Zemin", disc, dark, MapDraw.OrderText + 1, root).transform.localScale = Vector3.one * .88f;
                art.Place(art.Of(Icon.Oil), root, Vector2.zero, .8f, MapDraw.OrderText + 2);
            }
        }

        /// <summary>About as large on the screen from every height, and always beside the name of the city.</summary>
        public void Tick(float zoom)
        {
            float size = Mathf.Clamp(zoom * Size, Least, Most);
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].localScale = Vector3.one * size;
                marks[i].localPosition = cities[i] + new Vector2(0, size * .95f);
            }
        }
    }
}
