using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Trade routes on the map: flowing gold lines with lorries and freighters going both ways, and a burning ship where one was hit.</summary>
    public class MapTrades
    {
        /// <summary>One route as it is drawn, in the places of the map.</summary>
        public class Way
        {
            public TradeRoute route;
            public Vector2[] points;
            public float length, alpha;
            /// <summary>Between two enemies of the player, or an enemy and somebody else.</summary>
            public bool foreign;
            public bool preview;
            internal Mesh mesh;
            internal GameObject line;
            internal Material material;
            internal readonly SpriteRenderer[] rides = new SpriteRenderer[2];
            internal float phase, shown;
            internal Transform fire;
            internal bool gone;

            public Vector2 At(float far, out Vector2 way)
            {
                far = Mathf.Clamp(far, 0, length);
                for (int i = 1; i < points.Length; i++)
                {
                    float step = Vector2.Distance(points[i - 1], points[i]);
                    if (far <= step || i == points.Length - 1)
                    {
                        // Turning is spread over the pieces beside it.
                        way = (points[Mathf.Min(points.Length - 1, i + 1)] - points[Mathf.Max(0, i - 2)]).normalized;
                        return Vector2.Lerp(points[i - 1], points[i], step > 0 ? far / step : 0);
                    }
                    far -= step;
                }
                way = Vector2.right;
                return points[0];
            }
        }

        const float Farthest = 30, RidesTo = 13, Fade = 3, Lorry = .17f, Ship = .13f, Flow = 26, Low = .55f;
        const int OrderLine = MapDraw.OrderSelect + 2, OrderRide = MapDraw.OrderCity - 1;

        readonly World world;
        readonly MapData data;
        readonly MapDraw draw;
        readonly GameArt art;
        readonly LandMask mask;
        readonly Transform parent, upright;
        readonly BattleSmoke smoke;
        readonly List<Way> ways = new();
        Way preview;
        float flow;

        public int Viewer { get; set; }
        /// <summary>What is on the map now, the one that is only offered included.</summary>
        public IEnumerable<Way> Ways
        {
            get
            {
                foreach (var w in ways) if (!w.gone) yield return w;
                if (preview is { gone: false }) yield return preview;
            }
        }

        public MapTrades(World world, MapData data, MapDraw draw, GameArt art, LandMask mask, Transform parent, Transform upright)
        {
            (this.world, this.data, this.draw, this.art, this.mask, this.parent, this.upright) = (world, data, draw, art, mask, parent, upright);
            smoke = new BattleSmoke(upright, art, OrderRide + 1);
        }

        /// <summary>Shows a route that is not there yet; null takes it away.</summary>
        public void Offer(TradeRoute route)
        {
            if (preview != null && route != null && !preview.gone && preview.route.From == route.From && preview.route.To == route.To && preview.route.Sea == route.Sea)
            {
                preview.route = route;
                return;
            }
            if (preview != null)
            {
                preview.gone = true;
                ways.Add(preview);
                preview = null;
            }
            if (route != null)
            {
                preview = Make(route);
                preview.preview = true;
            }
        }

        bool Shows(TradeRoute t) => t.Of(Viewer) || t.Sea && world.ShowsTrade(Viewer, t);

        public void Tick(float zoom, float aspect, bool runs)
        {
            foreach (var w in ways) w.gone = true;
            foreach (var t in world.Trades)
            {
                if (!Shows(t)) continue;
                // A server's view brings new objects every time.
                var w = ways.Find(x => !x.preview && x.route.Id == t.Id) ?? Add(t);
                (w.route, w.gone, w.foreign) = (t, false, !t.Of(Viewer));
            }
            float dt = Time.unscaledDeltaTime;
            if (runs) flow += dt;
            float width = 2 * zoom * Mathf.Min(1, aspect);
            for (int i = ways.Count - 1; i >= 0; i--)
            {
                Draw(ways[i], zoom, width, dt, runs);
                if (!ways[i].gone || ways[i].alpha > 0) continue;
                Drop(ways[i]);
                ways.RemoveAt(i);
            }
            if (preview != null) Draw(preview, zoom, width, dt, true);
        }

        Way Add(TradeRoute t)
        {
            var w = Make(t);
            ways.Add(w);
            return w;
        }

        void Draw(Way w, float zoom, float width, float dt, bool runs)
        {
            w.alpha = Mathf.MoveTowards(w.alpha, w.gone ? 0 : 1, dt * Fade);
            float seen = w.alpha * (w.foreign ? .55f : 1) * Mathf.InverseLerp(Farthest, Farthest - 6, zoom);
            w.line.SetActive(seen > 0);
            float cut = w.route.Shut ? (float)w.route.Cut * w.length : 1e5f;
            w.material.SetFloat("_Alpha", seen);
            w.material.SetFloat("_Flow", flow * Flow);
            w.material.SetFloat("_Cut", cut);
            bool near = zoom < RidesTo && seen > 0;
            float size = Mathf.Clamp(width * (w.route.Sea ? .15f : .098f), .1f, w.route.Sea ? 1.6f : 1.05f);
            if (runs && !w.route.Shut) w.phase += dt * (w.route.Sea ? Ship : Lorry) * Mathf.Clamp(zoom / 5, .35f, 1.6f) / w.length;
            bool burns = w.route.Shut && w.route.Cut > 0 && near;
            for (int i = 0; i < 2; i++)
            {
                var ride = w.rides[i];
                // One each way; the other waits while the road is closed.
                float t = Mathf.Repeat(w.phase + i * .86f, 2), share = burns ? (float)w.route.Cut : t < 1 ? t : 2 - t;
                bool back = !burns && t >= 1;
                float end = Mathf.Min(share, 1 - share) * w.length, alpha = burns ? w.alpha : Mathf.Clamp01(end / (size * .5f)) * w.alpha * Mathf.InverseLerp(RidesTo, RidesTo - 2, zoom);
                ride.enabled = near && alpha > 0 && (!w.route.Shut || burns && i == 0) && w.length > size * 1.4f;
                if (!ride.enabled) continue;
                var at = w.At(share * w.length, out var way);
                if (back) way = -way;
                var look = MapTurn.In(way);
                // Each keeps to its right.
                var side = burns ? Vector2.zero : new Vector2(look.y, -look.x) * (size * (w.route.Sea ? .16f : .09f));
                float heading = LiveUnits.Heading(look);
                ride.sprite = art.Trader(w.route.Sea, Mathf.RoundToInt(heading / (2 * Mathf.PI) * 16));
                ride.transform.localPosition = MapTurn.In(at) + side;
                ride.transform.localScale = Vector3.one * size;
                ride.color = new Color(1, 1, 1, alpha * (w.foreign ? .85f : 1));
            }
            if (burns && !w.fire) w.fire = smoke.Burn();
            if (!burns && w.fire) Object.Destroy(w.fire.gameObject);
            if (!w.fire || !burns) return;
            w.fire.localPosition = MapTurn.In(w.At((float)w.route.Cut * w.length, out _)) + new Vector2(0, size * .1f);
            w.fire.localScale = Vector3.one * (size * .1f);
        }

        /// <summary>Where the freighter lies that was hit, in the upright layer.</summary>
        public Vector2? HitOf(TradeRoute t)
        {
            var w = ways.Find(x => !x.preview && x.route.Id == t.Id);
            return w == null ? null : MapTurn.In(w.At((float)t.Cut * w.length, out _));
        }

        Way Make(TradeRoute t)
        {
            var flat = t.Sea ? OnWater(t) : OnLand(t);
            var w = new Way { route = t, points = new Vector2[flat.Length / 2], phase = Roads.Chance(t.From, t.To) * 2 };
            for (int i = 0; i < w.points.Length; i++) w.points[i] = new Vector2(flat[i * 2], flat[i * 2 + 1]);
            for (int i = 1; i < w.points.Length; i++) w.length += Vector2.Distance(w.points[i - 1], w.points[i]);
            var strip = new StripBuilder();
            strip.Add(flat, -1, 1, false, 2);
            w.mesh = strip.Build("Ticaret yolu");
            w.material = art.TradeMaterial();
            w.material.SetFloat("_Alpha", 0);
            w.line = draw.Add("Ticaret yolu", w.mesh, w.material, OrderLine, parent).gameObject;
            for (int i = 0; i < 2; i++)
            {
                w.rides[i] = art.Place(null, upright, Vector2.zero, 1, OrderRide);
                w.rides[i].enabled = false;
            }
            return w;
        }

        static void Drop(Way w)
        {
            Object.Destroy(w.mesh);
            Object.Destroy(w.material);
            Object.Destroy(w.line);
            foreach (var r in w.rides) Object.Destroy(r.gameObject);
            if (w.fire) Object.Destroy(w.fire.gameObject);
        }

        /// <summary>Along the roads that are drawn between the cities.</summary>
        float[] OnLand(TradeRoute t)
        {
            var p = new List<float>();
            for (int i = 1; i < t.Path.Count; i++)
            {
                var leg = Roads.Between(data, mask, t.Path[i - 1], t.Path[i]);
                for (int k = i == 1 ? 0 : 2; k < leg.Length; k++) p.Add(leg[k]);
            }
            return StripBuilder.Smooth(p.ToArray(), 2);
        }

        float[] OnWater(TradeRoute t)
        {
            const float km = (float)GameSession.KilometresPerUnit;
            var course = world.CourseOf(t);
            var p = new List<float>();
            void Put((double x, double y) at)
            {
                p.Add((float)at.x / km);
                p.Add((float)at.y / km);
            }
            Put(world.HarbourOf(t.From));
            for (int i = 0; i < course.Count; i += 2) Put((course[i], course[i + 1]));
            Put(world.HarbourOf(t.To));
            return StripBuilder.Smooth(StripBuilder.Subdivide(p.ToArray(), .14f), 8);
        }
    }
}
