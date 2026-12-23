using System.Collections.Generic;
using Game.Rules;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>Planes on their way to a target and back, the hits they score, and the range of the chosen base.</summary>
    public class MapFlights
    {
        class Piece
        {
            public Transform root, plane;
            public SpriteRenderer sprite, shadow;
            public TextMeshPro count;
            public float angle;
        }

        const float Size = 10, MaxScale = .2f, MarkRadius = .42f, Kilometre = 1 / 100f;
        const int Order = MapDraw.OrderText + 16;

        readonly GameArt art;
        readonly Transform parent;
        readonly Dictionary<Flight, Piece> pieces = new();
        readonly List<Flight> gone = new();
        readonly GameObject range;
        readonly List<GameObject> marks = new();
        readonly System.Func<GameObject> makeMark;
        int rangeOf = -1;
        World world;

        public int Viewer { get; set; }

        public MapFlights(MapDraw draw, GameArt art, Transform parent)
        {
            this.art = art;
            this.parent = parent;
            var line = draw.Line(new Color(1f, .84f, .35f, .9f), .02f, 2.6f);
            range = draw.Add("Menzil", Circle((float)Balance.AirRange * Kilometre), line, MapDraw.OrderSelect + 1, parent).gameObject;
            var ring = Circle(MarkRadius);
            makeMark = () => draw.Add("Hedef üs", ring, line, MapDraw.OrderSelect + 1, parent).gameObject;
            range.SetActive(false);
        }

        public void Bind(World match) => world = match;

        static Mesh Circle(float radius)
        {
            var circle = new float[2 * 96];
            for (int i = 0; i < 96; i++)
            {
                float t = i * Mathf.PI / 48;
                circle[2 * i] = Mathf.Cos(t) * radius;
                circle[2 * i + 1] = Mathf.Sin(t) * radius;
            }
            var strip = new StripBuilder();
            strip.Add(circle, -1, 1, true);
            return strip.Build("Çember");
        }

        /// <summary>Draws how far planes reach from this base and rings the bases they can move to; -1 hides it.</summary>
        public void ShowRange(int province) => rangeOf = province;

        void DrawRange(System.Func<int, Vector2> center)
        {
            range.SetActive(rangeOf >= 0);
            int used = 0;
            if (rangeOf >= 0)
            {
                range.transform.localPosition = center(rangeOf);
                for (int p = 0; p < world.ProvinceCount; p++)
                {
                    if (p == rangeOf || world.OwnerOf(p) != Viewer || world.LevelOf(p, Building.Airbase) == 0 || world.AirDistance(rangeOf, p) > Balance.AirRange) continue;
                    if (used == marks.Count) marks.Add(makeMark());
                    marks[used].transform.localPosition = center(p);
                    marks[used++].SetActive(true);
                }
            }
            for (int i = used; i < marks.Count; i++) marks[i].SetActive(false);
        }

        public bool Sees(Flight f) => world.Knows(Viewer, f.Owner) || f.Target?.Owner == Viewer;

        public void Tick(float zoom, System.Func<int, Vector2> center)
        {
            if (world == null) return;
            DrawRange(center);
            foreach (var pair in pieces) if (!pair.Key.Alive || pair.Key.Phase == FlightPhase.Rearming) gone.Add(pair.Key);
            foreach (var f in gone)
            {
                Object.Destroy(pieces[f].root.gameObject);
                pieces.Remove(f);
            }
            gone.Clear();
            float scale = Mathf.Min(zoom * MapLabels.MarkerScale, MaxScale);
            foreach (var f in world.Flights)
            {
                if (f.Phase == FlightPhase.Rearming || !Sees(f)) continue;
                bool fresh = !pieces.TryGetValue(f, out var p);
                if (fresh) pieces[f] = p = Make(f);
                Vector2 home = center(f.Base), goal = new Vector2((float)f.X, (float)f.Y) * Kilometre;
                if (f.Phase == FlightPhase.Out && f.Target.Alive)
                {
                    var (x, y) = world.PointOf(f.Target);
                    goal = new Vector2((float)x, (float)y) * Kilometre;
                }
                float t = (float)world.ProgressOf(f);
                var (from, to) = f.Phase == FlightPhase.Out ? (home, goal) : (goal, home);
                float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
                p.angle = fresh ? angle : Mathf.LerpAngle(p.angle, angle, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime));
                p.root.localPosition = Vector2.Lerp(from, to, t);
                p.root.localScale = Vector3.one * scale;
                // Low over the airfield, high in between.
                float height = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)) * 2.2f + .6f;
                p.plane.localPosition = new Vector3(0, height);
                p.plane.localRotation = p.shadow.transform.localRotation = Quaternion.Euler(0, 0, p.angle);
                p.shadow.transform.localPosition = new Vector3(height * .5f, -height * .5f);
                p.count.rectTransform.localPosition = new Vector3(Size * .42f, height - Size * .38f);
                p.count.text = f.Count > 1 ? f.Count.ToString() : "";
            }
        }

        Piece Make(Flight f)
        {
            var root = new GameObject("Uçak").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = Order;
            var p = new Piece { root = root };
            p.shadow = art.Place(art.Of(Icon.Raid), root, Vector2.zero, Size, 0);
            p.shadow.color = new Color(0, 0, 0, .35f);
            p.sprite = art.Place(art.Of(Icon.Raid), root, Vector2.zero, Size, 1);
            p.sprite.color = Color.Lerp(Sides.Of(world, Viewer, f.Owner).Bright(), Color.white, .55f);
            p.plane = p.sprite.transform;
            p.count = MapLabels.Text("", root, 34, Color.Lerp(Sides.Of(world, Viewer, f.Owner).Bright(), Color.white, .4f));
            p.count.fontStyle = FontStyles.Bold;
            p.count.sortingOrder = 2;
            return p;
        }
    }
}
