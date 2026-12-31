using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Day and night on the map. Darkness runs from east to west with the clock of the match, the cities light up,
    /// and from close up every fire and muzzle flash lights the ground around it. The shaders darken themselves (Night.hlsl).
    /// </summary>
    public class Night
    {
        struct Light
        {
            public Vector2 at;
            public float size, life, strength, since;
        }

        class Flare
        {
            public Vector2 at;
            public float since;
            public Transform root;
            public SpriteRenderer canopy, glow;
        }

        const float Point = BattleEffects.Point, FlareSeconds = 6;
        /// <summary>At the fastest clock a day lasts less than half a minute, so the nights stay pale.</summary>
        const float FastFrom = 600, FastStrength = .32f;
        const int MostLights = 60, LightHeight = 225;

        static readonly int NightId = Shader.PropertyToID("_Night"), ViewId = Shader.PropertyToID("_NightView"), LightsId = Shader.PropertyToID("_NightLights"), TurnId = Shader.PropertyToID("_NightTurn"), SizeId = Shader.PropertyToID("_Size"), PowerId = Shader.PropertyToID("_Power");

        readonly Camera cam;
        readonly GameArt art;
        readonly Transform parent;
        readonly MeshRenderer lamps, townLamps;
        readonly Material lampMaterial, lightMaterial;
        readonly Vector2[] cities;
        readonly List<Light> lights = new();
        readonly List<Flare> flares = new();
        readonly Mesh blobs;
        readonly CommandBuffer commands = new() { name = "Gece ışıkları" };
        readonly List<Vector3> corners = new();
        readonly List<Color> shades = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> tris = new();
        RenderTexture target;
        float hour, strength;
        bool lit;

        public Night(Camera cam, GameArt art, MapData data, bool world, MapDraw draw, Transform parent, Transform upright)
        {
            this.cam = cam;
            this.art = art;
            this.parent = upright;
            lampMaterial = art.LampMaterial();
            // After the wire of the same order, below every name and army.
            lampMaterial.renderQueue++;
            lamps = draw.Add("Şehir ışıkları", CityLights.Build(data, world, false), lampMaterial, MapDraw.OrderWire, parent).GetComponent<MeshRenderer>();
            lamps.enabled = false;
            // From close up the towns are drawn with their own lights.
            townLamps = draw.Add("Kent merkezleri", CityLights.Build(data, world, true), lampMaterial, MapDraw.OrderWire, parent).GetComponent<MeshRenderer>();
            townLamps.enabled = false;
            cities = System.Array.ConvertAll(data.provinces, p => new Vector2(p.x, p.y));
            lightMaterial = art.GlowMaterial(Warm());
            blobs = new Mesh { name = "Işıklar" };
            blobs.MarkDynamic();
            RenderPipelineManager.beginCameraRendering += OnCamera;
            Shader.SetGlobalVector(NightId, Vector4.zero);
            Shader.SetGlobalVector(TurnId, new Vector4(1, 0));
        }

        /// <summary>The map has been turned. All lights here are places in the upright layer, and so is their picture.</summary>
        public void Turn(Spin spin)
        {
            for (int i = 0; i < lights.Count; i++)
            {
                var l = lights[i];
                l.at = spin.Of(l.at);
                lights[i] = l;
            }
            foreach (var f in flares) f.at = spin.Of(f.at);
            Shader.SetGlobalVector(TurnId, new Vector4(Mathf.Cos(MapTurn.Angle), Mathf.Sin(MapTurn.Angle)));
        }

        /// <summary>Steady lights of the towns in view: place, size in map units, strength. Set anew for every picture.</summary>
        public readonly List<(Vector2 at, float size, float power)> Pools = new();

        /// <summary>0 by day, 1 in the dead of night, the same as in Night.hlsl.</summary>
        public float DarkAt(Vector2 at)
        {
            at = MapTurn.Out(at);
            float h = Mathf.Repeat(hour + (at.x - 3.5f) * .1f, 24);
            return strength * (h > 12 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18.4f, 20.4f, h)) : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.8f, 6.8f, h)));
        }

        /// <summary>Something burns or flashes there. Lengths in points, like those of <see cref="BattleEffects"/>.</summary>
        public void Shine(Vector2 at, float size, float life, float power = 1)
        {
            if (strength <= 0 || lights.Count >= MostLights) return;
            lights.Add(new Light { at = at, size = size * Point, life = life, strength = power, since = Time.unscaledTime });
        }

        /// <summary>A star shell on its parachute; false where it is bright enough or one is burning.</summary>
        public bool Launch(Vector2 at)
        {
            if (DarkAt(at) < .7f || flares.Count > 2) return false;
            var root = new GameObject("Aydınlatma fişeği").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<SortingGroup>().sortingOrder = MapDraw.OrderText + 14;
            if (!canopy) canopy = BattleEffects.Cut(Parachute());
            if (!star) star = BattleEffects.Cut(BattleEffects.Paint("Fişek", 64, d => d < .09f ? Color.white : Color.Lerp(new Color(.95f, .86f, .6f), Color.black, Mathf.Pow((d - .09f) / .91f, .42f))));
            var f = new Flare { at = at, since = Time.unscaledTime, root = root, canopy = art.Place(canopy, root, new Vector2(0, 24) * Point, 46 * Point, 0) };
            if (!starMaterial) starMaterial = art.GlowMaterial(star.texture, true);
            f.glow = art.Place(star, root, Vector2.zero, 150 * Point, 1);
            f.glow.sharedMaterial = starMaterial;
            flares.Add(f);
            return true;
        }

        static Sprite canopy, star;
        static Material starMaterial;

        /// <param name="time">Hours since midnight.</param>
        /// <param name="speed">Game seconds per real second.</param>
        /// <param name="near">Battles are seen from close up.</param>
        public void Tick(double time, float speed, bool near)
        {
            hour = (float)(time % 24);
            // Pausing changes nothing.
            float goal = speed <= 0 ? strength : speed > FastFrom ? FastStrength : 1;
            strength = strength <= 0 ? goal : Mathf.MoveTowards(strength, goal, Time.unscaledDeltaTime * .7f);
            float zoom = cam.orthographicSize, now = Time.unscaledTime;
            Vector2 eye = MapTurn.In(cam.transform.position), half = new(zoom * cam.aspect, zoom);
            float dark = Mathf.Max(DarkAt(eye - new Vector2(half.x, 0)), Mathf.Max(DarkAt(eye), DarkAt(eye + new Vector2(half.x, 0))));
            if (MapTurn.Turned) dark = Mathf.Max(dark, Mathf.Max(DarkAt(eye - new Vector2(0, half.y)), DarkAt(eye + new Vector2(0, half.y))));
            if (lamps.enabled != dark > 0) lamps.enabled = dark > 0;
            bool far = dark > 0 && zoom >= MapLabels.CloseFrom;
            if (townLamps.enabled != far) townLamps.enabled = far;
            // Lights keep about their size on the screen, a little larger from close up.
            lampMaterial.SetFloat(SizeId, zoom / 450 * Mathf.Pow(6.2f / zoom, .3f));
            // From far away the cities run into each other.
            lampMaterial.SetFloat(PowerId, Mathf.Lerp(1, .5f, Mathf.InverseLerp(8, 20, zoom)));

            for (int i = flares.Count - 1; i >= 0; i--)
            {
                var f = flares[i];
                float t = now - f.since;
                if (t > FlareSeconds || !near)
                {
                    Object.Destroy(f.root.gameObject);
                    flares.RemoveAt(i);
                    continue;
                }
                f.root.localPosition = f.at + new Vector2(9, -11) * (t * Point);
                float shine = Burning(t);
                f.canopy.color = new Color(1, 1, 1, shine * .85f);
                f.glow.color = new Color(1, 1, 1, shine);
            }
            for (int i = lights.Count - 1; i >= 0; i--) if (now - lights[i].since >= lights[i].life) lights.RemoveAt(i);

            lit = near && dark > 0;
            if (lit) Draw(eye, half, now);
            Shader.SetGlobalVector(NightId, new Vector4(hour, strength, 1 - Mathf.InverseLerp(BattleStages.From, 5.5f, zoom), lit ? 1 : 0));
        }

        static float Burning(float t) => Mathf.Clamp01(t * 2) * (1 - Mathf.Clamp01(t - FlareSeconds + 1)) * (.92f + .08f * Mathf.Sin(Time.unscaledTime * 31));

        /// <summary>No match, no night.</summary>
        public void Off()
        {
            lamps.enabled = townLamps.enabled = lit = false;
            strength = 0;
            Shader.SetGlobalVector(NightId, Vector4.zero);
        }

        /// <summary>The lights go in front of the picture they belong to; drawing them at once would make the device wait.</summary>
        void OnCamera(ScriptableRenderContext context, Camera next)
        {
            if (lit && next == cam) context.ExecuteCommandBuffer(commands);
        }

        /// <summary>The map is taken down.</summary>
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            lit = false;
            commands.Dispose();
            Object.Destroy(blobs);
            if (target) target.Release();
            Object.Destroy(target);
            Shader.SetGlobalVector(NightId, Vector4.zero);
        }

        // ---- The picture of all lights, laid over the part of the map in view ----

        void Draw(Vector2 eye, Vector2 half, float now)
        {
            int width = Mathf.Clamp(Mathf.RoundToInt(LightHeight * cam.aspect), 64, 1024);
            if (!target || target.width != width)
            {
                if (target) target.Release();
                target = new RenderTexture(width, LightHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Gece ışıkları", wrapMode = TextureWrapMode.Clamp };
            }
            corners.Clear();
            shades.Clear();
            uvs.Clear();
            tris.Clear();
            foreach (var l in lights) Blob(l.at, l.size, l.strength * (1 - (now - l.since) / l.life));
            foreach (var f in flares)
            {
                float shine = Burning(now - f.since);
                Vector2 at = (Vector2)f.root.localPosition - new Vector2(0, 150 * Point);
                Blob(at, 1250 * Point, shine * .95f);
                Blob(at, 700 * Point, shine * .5f);
            }
            foreach (var p in Pools) Blob(p.at, p.size, p.power);
            // Without its town only the name is lit.
            foreach (var city in cities)
            {
                var c = MapTurn.In(city);
                if (Mathf.Abs(c.x - eye.x) < half.x + 1 && Mathf.Abs(c.y - eye.y) < half.y + 1) Blob(c, 280 * Point, Pools.Count > 0 ? .16f : .48f);
            }
            void Blob(Vector2 at, float size, float power)
            {
                int first = corners.Count;
                // Light lies flat on the ground.
                Vector2 middle = (at - eye) / half, r = new Vector2(size * .5f, size * .36f) / half;
                for (int k = 0; k < 4; k++)
                {
                    float x = k is 1 or 2 ? 1 : -1, y = k > 1 ? 1 : -1;
                    corners.Add(new Vector3(middle.x + x * r.x, middle.y + y * r.y));
                    uvs.Add(new Vector2(x * .5f + .5f, y * .5f + .5f));
                    shades.Add(new Color(1, 1, 1, Mathf.Clamp01(power)));
                }
                tris.Add(first); tris.Add(first + 2); tris.Add(first + 1); tris.Add(first); tris.Add(first + 3); tris.Add(first + 2);
            }
            blobs.Clear();
            blobs.SetVertices(corners);
            blobs.SetColors(shades);
            blobs.SetUVs(0, uvs);
            blobs.SetTriangles(tris, 0);
            commands.Clear();
            commands.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            commands.ClearRenderTarget(false, true, Color.clear);
            commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-1, 1, -1, 1, -1, 1));
            commands.DrawMesh(blobs, Matrix4x4.identity, lightMaterial, 0, 0);
            Shader.SetGlobalTexture(LightsId, target);
            Shader.SetGlobalVector(ViewId, new Vector4(eye.x - half.x, eye.y - half.y, .5f / half.x, .5f / half.y));
        }

        /// <summary>Firelight; plain numbers, not a picture, so without colour correction.</summary>
        static Texture2D Warm()
        {
            const int n = 64;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Ateş ışığı", wrapMode = TextureWrapMode.Clamp };
            Color a = new(1, .84f, .59f), b = new(.5f, .333f, .176f);
            var pixels = new Color[n * n];
            for (int i = 0; i < pixels.Length; i++)
            {
                float d = new Vector2(i % n + .5f - n / 2f, i / n + .5f - n / 2f).magnitude / (n / 2f);
                pixels[i] = d < .4f ? Color.Lerp(a, b, d / .4f) : Color.Lerp(b, Color.black, Mathf.Clamp01((d - .4f) / .6f));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>A canopy with two lines down to the light.</summary>
        static Texture2D Parachute()
        {
            const int n = 64;
            var pixels = new Color[n * n];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % n + .5f) / n * 2 - 1, y = (float)(i / n) / n;
                float dome = y > .7f ? Mathf.Clamp01((1 - new Vector2(x / .66f, (y - .7f) / .27f).magnitude) * 14) : 0;
                float line = y <= .7f ? Mathf.Clamp01(1.6f - Mathf.Abs(Mathf.Abs(x) - .62f * y / .7f) * 32) * .75f : 0;
                pixels[i] = new Color(.88f, .89f, .87f, Mathf.Max(dome, line));
            }
            return BattleEffects.Make("Paraşüt", n, pixels);
        }
    }

    /// <summary>Where lights burn at night: thick around the cities, strung along the ways between them, thin over the land.</summary>
    static class CityLights
    {
        const float RuralArea = 1500, RoadStep = .075f, Settled = 1.7f, Lonely = .05f;

        /// <param name="world">The map is <see cref="Rules.MatchMaps.World"/>.</param>
        /// <param name="towns">Only the lights in the towns, or only those outside.</param>
        public static Mesh Build(MapData data, bool world, bool towns)
        {
            var dice = new System.Random(5);
            float Next(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            float Bell(float width) => width * Mathf.Sqrt(-2 * Mathf.Log(1 - (float)dice.NextDouble())) * Mathf.Cos(Next(0, Mathf.PI * 2));
            var verts = new List<Vector3>();
            var uvs = new List<Vector4>();
            var tris = new List<int>();
            void Dot(float x, float y, float size, float power, bool town = false)
            {
                // Brightness in hundredths, and behind the point the turn at which it goes on.
                float code = Mathf.Max(1, Mathf.Round(power * 100)) + Next(0, .99f);
                if (town != towns) return;
                int first = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(new Vector3(x, y));
                    uvs.Add(new Vector4(k is 1 or 2 ? 1 : -1, k > 1 ? 1 : -1, size, code));
                }
                tris.Add(first); tris.Add(first + 2); tris.Add(first + 1); tris.Add(first); tris.Add(first + 3); tris.Add(first + 2);
            }
            for (int n = 0; n < data.provinces.Length; n++)
            {
                var p = data.provinces[n];
                Dot(p.x, p.y, p.capital ? 64 : 38, .34f, true);
                for (int i = p.capital ? 46 : 20; i > 0; i--)
                {
                    float turn = Next(0, Mathf.PI * 2), far = Mathf.Abs(Bell(p.capital ? .17f : .1f));
                    float x = p.x + Mathf.Cos(turn) * far * 1.2f, y = p.y + Mathf.Sin(turn) * far;
                    if (Inside(p, x, y)) Dot(x, y, Next(4, 10), Next(.5f, 1), true);
                }
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = x0, y1 = x1;
                foreach (var ring in p.rings)
                    for (int i = 0; i < ring.p.Length; i += 2)
                    {
                        x0 = Mathf.Min(x0, ring.p[i]);
                        x1 = Mathf.Max(x1, ring.p[i]);
                        y0 = Mathf.Min(y0, ring.p[i + 1]);
                        y1 = Mathf.Max(y1, ring.p[i + 1]);
                    }
                for (int i = (int)(p.area / (world ? 2 * RuralArea : RuralArea)); i > 0; i--)
                {
                    float x = Next(x0, x1), y = Next(y0, y1);
                    // The provinces of the world are so wide that people live around the city, not in the woods and on the ice behind it.
                    if (world && Next(0, 1) > Lonely + Mathf.Exp(-((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y)) / (Settled * Settled))) continue;
                    if (Inside(p, x, y)) Dot(x, y, Next(3.4f, 8), Next(.35f, .85f));
                }
                foreach (int m in p.neighbors)
                {
                    if (m < n) continue;
                    var q = data.provinces[m];
                    var way = new Vector2(q.x - p.x, q.y - p.y);
                    float length = way.magnitude, bend = Next(-.12f, .12f);
                    for (int i = 0; i < (int)(length / RoadStep); i++)
                    {
                        float t = (i + Next(0, .6f)) * RoadStep / length, side = Mathf.Sin(t * Mathf.PI) * bend;
                        float x = p.x + way.x * t - way.y * side, y = p.y + way.y * t + way.x * side;
                        if (Next(0, 1) < .55f && (Inside(p, x, y) || Inside(q, x, y))) Dot(x, y, Next(2.6f, 4.6f), Next(.2f, .5f));
                    }
                }
            }
            var mesh = new Mesh { name = "Şehir ışıkları", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static bool Inside(ProvinceData p, float x, float y)
        {
            foreach (var ring in p.rings) if (MapView.Inside(new Vector2(x, y), ring.p)) return true;
            return false;
        }
    }
}
