using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>Artillery shells arching to their target, and the range of the chosen guns or ships.</summary>
    public class MapShells
    {
        class Shell
        {
            public Transform root;
            public SpriteRenderer body, shadow;
            public Vector2 from, to;
            public float start;
        }

        const float FlightSeconds = .9f, Gap = .13f, Kilometre = 1 / 100f;
        const int Salvo = 3, MostShells = 30, Order = MapDraw.OrderText + 15;

        readonly GameArt art;
        readonly Transform parent;
        readonly MapArmies armies;
        readonly GameObject range, sea, coast;
        double shellReach = Balance.ShellRange, fleetReach = Balance.FleetRange;
        static Sprite streak;
        readonly List<Shell> shells = new();
        World world;

        public int Viewer { get; set; }
        /// <summary>Both are ships on stage, where they fire at each other themselves.</summary>
        public System.Func<Army, Army, bool> Staged = (_, _) => false;

        public MapShells(MapDraw draw, GameArt art, Transform parent, MapArmies armies)
        {
            this.art = art;
            this.parent = parent;
            this.armies = armies;
            GameObject Ring(string name, double km, Color color)
            {
                var ring = draw.Add(name, MapFlights.Circle((float)km * Kilometre), draw.Line(color, .02f, 2.2f), MapDraw.OrderSelect + 1, parent).gameObject;
                ring.SetActive(false);
                return ring;
            }
            range = Ring("Topçu menzili", Balance.ShellRange, new Color(1f, .62f, .25f, .75f));
            sea = Ring("Gemi menzili", Balance.FleetRange, new Color(.55f, .85f, 1f, .75f));
            coast = Ring("Kıyı menzili", Balance.CoastRange, new Color(1f, .62f, .25f, .6f));
        }

        /// <summary>Research lets guns fire farther.</summary>
        static void SetReach(GameObject ring, ref double now, double km)
        {
            if (now == km) return;
            now = km;
            var filter = ring.GetComponent<MeshFilter>();
            Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = MapFlights.Circle((float)km * Kilometre);
        }

        public void Bind(World match)
        {
            world = match;
            world.Shelled += OnShelled;
        }

        public bool Sees(Army guns, Army target) => world.Knows(Viewer, guns.Owner) || target.Owner == Viewer;

        void OnShelled(Army guns, Army target)
        {
            if (!Sees(guns, target) || Staged(guns, target)) return;
            Fire(armies.Standing(guns), armies.Standing(target), Mathf.Min(Salvo, guns.IsFleet ? 2 * guns.Size : guns.CountOf(Unit.Artillery)));
        }

        /// <param name="from">In the upright layer, like the other end.</param>
        public void Fire(Vector2 from, Vector2 to, int count)
        {
            for (int i = 0; i < count && shells.Count < MostShells; i++)
            {
                var root = new GameObject("Mermi").transform;
                root.SetParent(parent, false);
                shells.Add(new Shell
                {
                    root = root,
                    shadow = Put(root, new Color(0, 0, 0, .4f), Order),
                    body = Put(root, Color.white, Order + 1),
                    from = from,
                    to = to + Random.insideUnitCircle * .12f,
                    start = Time.unscaledTime + i * Gap
                });
            }
        }

        /// <summary>The map has been turned.</summary>
        public void Turn(Spin spin)
        {
            foreach (var s in shells) (s.from, s.to) = (spin.Of(s.from), spin.Of(s.to));
        }

        SpriteRenderer Put(Transform root, Color color, int order)
        {
            var sprite = art.Place(Streak, root, Vector2.zero, 1, order);
            sprite.color = color;
            sprite.enabled = false;
            return sprite;
        }

        public void Tick(float zoom, Army chosen)
        {
            if (world == null) return;
            bool open = chosen != null && chosen.Alive && !chosen.OnRoad && chosen.CountOf(Unit.Artillery) > 0;
            bool fleet = chosen != null && chosen.Alive && chosen.IsFleet;
            Show(range, open);
            Show(sea, fleet);
            Show(coast, fleet);
            if (open) SetReach(range, ref shellReach, world.ShellRangeOf(chosen.Owner));
            if (fleet) SetReach(sea, ref fleetReach, world.FleetRangeOf(chosen.Owner));
            void Show(GameObject ring, bool on)
            {
                if (ring.activeSelf != on) ring.SetActive(on);
                if (on) ring.transform.localPosition = armies.Point(chosen);
            }
            float scale = Mathf.Min(zoom * MapLabels.MarkerScale, .2f) * MapLabels.Grow;
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i];
                float t = (Time.unscaledTime - s.start) / FlightSeconds;
                if (t < 0) continue;
                if (t >= 1)
                {
                    armies.Burst(s.to, .55f);
                    Object.Destroy(s.root.gameObject);
                    shells.RemoveAt(i);
                    continue;
                }
                float top = Mathf.Min(1.1f, Vector2.Distance(s.from, s.to) * .4f);
                Vector2 way = s.to - s.from, ground = s.from + way * t;
                Vector2 slope = way + new Vector2(0, 4 * top * (1 - 2 * t));
                s.body.enabled = s.shadow.enabled = true;
                s.body.transform.localPosition = ground + new Vector2(0, 4 * top * t * (1 - t) + 4 * scale);
                s.body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(slope.y, slope.x) * Mathf.Rad2Deg);
                s.body.transform.localScale = new Vector3(5.5f, 5.5f, 1) * scale;
                s.shadow.transform.localPosition = ground;
                s.shadow.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                s.shadow.transform.localScale = new Vector3(3, 3, 1) * scale;
            }
        }

        /// <summary>A glowing shell with its trail, nose at the right end.</summary>
        public static Sprite Streak => streak ? streak : streak = MakeStreak();

        static Sprite MakeStreak()
        {
            const int w = 64, h = 16;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Mermi", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float along = (x + .5f) / w, across = Mathf.Abs((y + .5f) / h * 2 - 1);
                    var c = Color.Lerp(new Color(1f, .45f, .12f), new Color(1f, .95f, .75f), along);
                    float width = Mathf.Lerp(.15f, .7f, along) * Mathf.Sqrt(Mathf.Clamp01((1 - along) * 8));
                    c.a = Mathf.Clamp01((width - across) * 5) * along;
                    texture.SetPixel(x, y, c);
                }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(1, .5f), w, 0, SpriteMeshType.FullRect);
        }
    }
}
