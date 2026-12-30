using UnityEngine;

namespace Game
{
    /// <summary>
    /// Fire, smoke, earth and sparks of the battles seen from close up. One set of particle systems serves all of them.
    /// Lengths are in points: a screen 900 points high at the closest zoom.
    /// </summary>
    public class BattleEffects
    {
        /// <summary>Map units per point.</summary>
        public const float Point = .0049f;
        public const int Above = 20000, Below = -20000;

        readonly Transform root;
        readonly ParticleSystem smoke, dirt, glow, ball, fire, sparks, tracers, water, columns, rings;
        readonly Night night;
        // The pictures are the same for every set of systems.
        static Texture2D clouds, soft, flames, ring;
        static Sprite scorch, dot;
        public Sprite Scorch => scorch;
        public Sprite Dot => dot;
        /// <summary>A soft lamp, to be drawn with <see cref="LampMaterial"/>.</summary>
        public Sprite Lamp => lamp ? lamp : lamp = Cut(soft);
        public Material LampMaterial { get; }
        static Sprite lamp;

        static readonly Color Dark = new(.19f, .175f, .165f), Grey = new(.8f, .78f, .74f), Earth = new(.6f, .49f, .35f), Foam = new(.86f, .95f, 1);

        /// <param name="night">Null where it is always day.</param>
        /// <param name="sea">Water is thrown up too.</param>
        public BattleEffects(Transform root, GameArt art, Night night, bool sea = false)
        {
            this.root = root;
            this.night = night;
            if (!clouds) clouds = Clouds();
            if (!soft) soft = Glow();
            if (!BattleEffects.flames) BattleEffects.flames = Flames();
            if (!scorch) scorch = Cut(Burn());
            if (!dot) dot = Cut(Disc());
            var smokes = art.SceneMaterial(clouds);
            var light = art.GlowMaterial(soft);
            LampMaterial = art.GlowMaterial(soft, true);
            var flames = art.GlowMaterial(BattleEffects.flames);
            dirt = Add("Toprak", smokes, Above, 200, 1.1f, .35f, 1, .85f, 260);
            fire = Add("Alev", flames, Above + 1, 160, .7f, 1, .32f, .95f);
            smoke = Add("Duman", smokes, Above + 2, 600, 1.1f, .35f, 1, 1);
            ball = Add("Ateş topu", flames, Above + 3, 80, .7f, .45f, 1, .55f);
            glow = Add("Parlama", light, Above + 4, 120, .7f, 1, .7f, 1);
            sparks = Add("Kıvılcım", light, Above + 5, 300, 1, 1, .6f, 1, 480);
            tracers = Add("İz", light, Above + 6, 80, .1f, 1, 1, 1);
            Stretch(sparks, .035f);
            Stretch(tracers, .05f);
            if (!sea) return;
            if (!ring) ring = Ring();
            rings = Add("Halka", art.SceneMaterial(ring), Below + 5, 60, 1, .25f, 1, 1);
            water = Add("Su", smokes, Above, 400, 1.1f, .35f, 1, .85f, 430);
            columns = Add("Su sütunu", smokes, Above + 1, 40, .8f, 1, 1, .9f);
            columns.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0, .5f);
            // Shoots up, stands for a moment and falls back.
            var rise = new AnimationCurve();
            for (int i = 0; i <= 8; i++) rise.AddKey(i / 8f, Mathf.Sin(Mathf.Min(1, i / 8f * 1.35f) * Mathf.PI / 2) * (1 - Mathf.Max(0, i / 8f - .55f) * 1.3f));
            var size = columns.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, rise);
        }

        internal static Sprite Cut(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), t.width, 0, SpriteMeshType.FullRect);

        // ---- What happens ----

        public void Flash(Vector2 at, float size, float life = .1f) => Flash(at, size, life, Color.white);
        public void Flash(Vector2 at, float size, float life, Color color)
        {
            Emit(glow, at, Vector2.zero, size, life, color);
            if (size > 40) night?.Shine(at - new Vector2(0, size * .1f) * Point, size * 3.2f, life * 2.2f);
        }

        /// <summary>A small steady light that is set anew for every picture, such as the fire of an engine.</summary>
        public void Glim(Vector2 at, float size) => Emit(glow, at, Vector2.zero, size, .03f, Color.white);

        /// <summary>A burning flare sinking to the ground.</summary>
        public void Flare(Vector2 at, Vector2 speed)
        {
            Emit(glow, at, speed / Point, 32, 1.5f, new Color(1, .95f, .9f));
            night?.Shine(at, 260, .8f, .5f);
        }

        /// <summary>A short white thread in the air, behind a missile or a wing tip.</summary>
        public void Thread(Vector2 at, float size, float life, float alpha)
        {
            Emit(smoke, at, new Vector2(Range(6), Random.Range(-2f, 8)), size, life, new Color(1, 1, 1, alpha));
        }

        /// <summary>White air left behind by a jet.</summary>
        /// <param name="speed">Points a second.</param>
        public void Streak(Vector2 at, Vector2 speed, float size, float life, float alpha) => Emit(smoke, at, speed, size, life, new Color(1, 1, 1, alpha));

        /// <summary>A shell falls into the water.</summary>
        public void Splash(Vector2 at, float k)
        {
            for (int i = 0; i < 2; i++)
            {
                Emit(columns, at + new Vector2(i * Range(7) * k, -4 * k) * Point, Vector2.zero, new Vector2(i == 0 ? 50 : 66, i == 0 ? 160 : 118) * k, i == 0 ? 1.05f : 1.2f, Foam);
                Emit(water, at - new Vector2(0, 4) * Point, Vector2.zero, new Vector2(110, 42) * k, 1.1f, new Color(1, 1, 1, .8f), 0);
            }
            for (int i = 0; i < 18; i++)
            {
                float a = Mathf.PI / 2 + Range(.24f), v = Random.Range(90, 330) * k;
                Emit(water, at + new Vector2(Range(8) * k, 0) * Point, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, Random.Range(26, 46) * k, Random.Range(.7f, 1.35f), Foam);
            }
            Ripple(at, 125 * k, 1.8f, .34f);
        }

        /// <summary>A ring running over the water.</summary>
        public void Ripple(Vector2 at, float size, float life, float alpha) =>
            Emit(rings, at, Vector2.zero, new Vector2(size, size * .48f), life, new Color(.81f, .9f, .94f, alpha), 0);

        /// <summary>White water where a ship cuts or leaves the sea.</summary>
        public void Spray(Vector2 at, Vector2 speed, float size, float life, float alpha) => Emit(smoke, at, speed, size, life, new Color(Foam.r, Foam.g, Foam.b, alpha));

        public void Smoke(Vector2 at, int count, bool black, float size, float spread, float life, float alpha)
        {
            var color = black ? Dark : Grey;
            for (int i = 0; i < count; i++)
            {
                color.a = alpha;
                Emit(smoke, at + new Vector2(Range(spread) * .4f, Range(spread) * .3f) * Point, new Vector2(Range(spread) + 8, Random.Range(.3f, 1.3f) * spread),
                    size * Random.Range(1.3f, 2f), life * Random.Range(.7f, 1.2f), color);
            }
        }

        /// <summary>What a chimney or a cooling tower gives off.</summary>
        public void Fume(Vector2 at, bool steam, float k)
        {
            var color = steam ? new Color(1, 1, 1, .36f) : new Color(Grey.r, Grey.g, Grey.b, .42f);
            Emit(smoke, at + new Vector2(Range(steam ? 6 : 1) * k, 0) * Point, new Vector2(Random.Range(8, 16), steam ? Random.Range(11, 18) : Random.Range(15, 24)) * k,
                (steam ? Random.Range(44, 66) : Random.Range(30, 46)) * k, Random.Range(2.4f, 3.7f), color);
        }

        /// <summary>Builders at work, or a house going up.</summary>
        public void Puff(Vector2 at, int count, float k)
        {
            for (int i = 0; i < count; i++)
                Emit(smoke, at + new Vector2(Range(42), Random.Range(-16, 10)) * (k * Point), new Vector2(Range(26), Random.Range(4, 20)) * k, Random.Range(48, 80) * k, Random.Range(.8f, 1.5f), new Color(Grey.r, Grey.g, Grey.b, .5f));
        }

        public void Dust(Vector2 at, int count, float size)
        {
            for (int i = 0; i < count; i++) Emit(dirt, at, new Vector2(Range(26), Random.Range(20, 70)), size * Random.Range(.8f, 1.4f), Random.Range(.5f, .9f), Earth);
        }

        public void Sparks(Vector2 at, int count, float speed, bool around = false)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0, around ? Mathf.PI * 2 : Mathf.PI);
                Emit(sparks, at, new Vector2(Mathf.Cos(a) * Random.Range(.3f, 1), Mathf.Sin(a) * Random.Range(.4f, 1)) * speed, 5, Random.Range(.3f, .8f), new Color(1, .85f, .6f));
            }
        }

        public void Tracer(Vector2 from, Vector2 to, bool thin)
        {
            const float life = .1f;
            Emit(tracers, from, (to - from) / Point / life, thin ? 5 : 11, life, thin ? new Color(1, .9f, .6f, .85f) : Color.white);
        }

        /// <summary>A shell throws up the ground.</summary>
        public void Hit(Vector2 at, float k)
        {
            Flash(at, 70 * k, .12f);
            for (int i = 0; i < 16; i++)
            {
                float a = Mathf.PI / 2 + Range(.55f), v = Random.Range(60, 230) * k;
                Emit(dirt, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, Random.Range(34, 64) * k, Random.Range(.6f, 1.2f), Earth);
            }
            Sparks(at, 8, 150 * k);
            Smoke(at, 4, false, 50 * k, 22, 2, .4f);
        }

        /// <summary>A vehicle blows up. Its smoke follows with <see cref="After"/>.</summary>
        public void Blast(Vector2 at)
        {
            Flash(at, 330, .16f);
            Flash(at + new Vector2(0, 10) * Point, 200, .42f);
            Fireball(at, 1, 20);
            Sparks(at, 34, 330, true);
            night?.Shine(at, 900, 1.1f, .9f);
        }

        public void Fireball(Vector2 at, float k, int count)
        {
            for (int i = 0; i < count; i++)
                Emit(ball, at + new Vector2(Range(30), Random.Range(-10, 16)) * (k * Point), new Vector2(Range(50), Random.Range(10, 90)), Random.Range(90, 140) * k, Random.Range(.4f, .8f), Color.white);
        }

        public void After(Vector2 at) => Smoke(at + new Vector2(0, 34) * Point, 12, true, 95, 40, 3, .75f);

        /// <summary>One lick of flame and now and then a cloud from a burning wreck.</summary>
        /// <param name="k">Size.</param>
        public void Burn(Vector2 at, float seconds, float strength, float k = 1)
        {
            if (Random.value < seconds * 9 * strength)
                Emit(fire, at + new Vector2(Random.Range(-22, 18), 14 + Range(6)) * (k * Point), new Vector2(Random.Range(-4, 8), Random.Range(22, 46)), 44 * k, Random.Range(.4f, .8f), Color.white);
            if (Random.value < seconds * 7) night?.Shine(at + new Vector2(0, 8) * Point, Random.Range(230, 300) * k, .3f, .55f * strength);
            if (Random.value >= seconds * 5 * Mathf.Sqrt(strength)) return;
            var color = Dark;
            color.a = .62f;
            Emit(smoke, at + new Vector2(Range(8), 30) * (k * Point), new Vector2(Random.Range(6, 18), Random.Range(28, 46)), Random.Range(80, 120) * k, Random.Range(2.4f, 3.6f), color);
        }

        static ParticleSystem.Particle[] moved = new ParticleSystem.Particle[600];

        /// <summary>The map has been turned: what is in the air stays over its place.</summary>
        public void Turn(Spin spin)
        {
            foreach (var s in new[] { smoke, dirt, glow, ball, fire, sparks, tracers, water, columns, rings })
            {
                if (!s || s.particleCount == 0) continue;
                int count = s.GetParticles(moved);
                for (int i = 0; i < count; i++) moved[i].position = spin.Of(moved[i].position);
                s.SetParticles(moved, count);
            }
        }

        public void Clear()
        {
            foreach (var s in new[] { smoke, dirt, glow, ball, fire, sparks, tracers, water, columns, rings }) if (s) s.Clear();
        }

        static float Range(float v) => Random.Range(-v, v);

        void Emit(ParticleSystem system, Vector2 at, Vector2 speed, float size, float life, Color color) =>
            Emit(system, at, speed, new Vector2(size, size), life, color, system == fire ? 0 : Random.Range(0, 360f));

        void Emit(ParticleSystem system, Vector2 at, Vector2 speed, Vector2 size, float life, Color color, float turn = 0)
        {
            // Light and fire tell what happens; of the rest half will do.
            if (!Visuals.FullEffects && (system == smoke || system == dirt || system == sparks || system == water) && Random.value < .5f) return;
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = speed * Point,
                startSize3D = new Vector3(size.x, size.y, size.x) * Point,
                startLifetime = life,
                startColor = color,
                rotation = turn
            }, 1);
        }

        // ---- Making the systems ----

        ParticleSystem Add(string name, Material material, int order, int most, float fade, float from, float to, float alpha, float fall = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.useUnscaledTime = true;
            main.maxParticles = most;
            main.startSpeed = 0;
            main.startSize3D = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            var grow = new AnimationCurve();
            for (int i = 0; i <= 6; i++) grow.AddKey(i / 6f, Mathf.Lerp(from, to, Mathf.Sqrt(i / 6f)));
            size.size = new ParticleSystem.MinMaxCurve(1, grow);
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            // Short-lived light is there at once; clouds need a moment.
            float Left(float t) => alpha * Mathf.Pow(1 - t, fade);
            bool cloud = from < .4f;
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(cloud ? 0 : alpha, 0), new GradientAlphaKey(Left(.1f), .1f), new GradientAlphaKey(Left(.4f), .4f), new GradientAlphaKey(Left(.7f), .7f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            if (fall > 0)
            {
                var force = system.forceOverLifetime;
                force.enabled = true;
                force.y = -fall * Point;
            }
            if (material.mainTexture.width == 256)
            {
                var sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = 2;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0, .999f);
            }
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = material;
            rend.sortingOrder = order;
            rend.maxParticleSize = 5;
            system.Play();
            return system;
        }

        static void Stretch(ParticleSystem system, float seconds)
        {
            var rend = system.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 1;
            rend.velocityScale = seconds;
        }

        // ---- Pictures ----

        /// <summary>Four clouds of overlapping puffs, light enough to be tinted.</summary>
        static Texture2D Clouds() => Sheet("Bulut", 128, 2, 26, 30, 14, 32, (d, shade) => new Color(shade, shade, shade, .34f * (1 - d)), false);

        static Texture2D Burn() => Sheet("Yanık", 128, 1, 60, 35, 8, 23, (d, _) => new Color(.09f, .08f, .06f, .2f * (1 - d)), false);

        static Texture2D Flames() => Sheet("Alevler", 128, 2, 14, 22, 12, 26, (d, _) =>
            d < .5f ? Color.Lerp(new Color(.5f, .37f, .16f), new Color(.28f, .11f, .02f), d * 2) : Color.Lerp(new Color(.28f, .11f, .02f), Color.black, d * 2 - 1), true);

        /// <summary>A thin ring, softer towards its middle.</summary>
        static Texture2D Ring() => Paint("Halka", 128, d => new Color(1, 1, 1, d > .93f ? Mathf.Clamp01((.99f - d) / .06f) : Mathf.Pow(Mathf.InverseLerp(.72f, .93f, d), 3)));

        static Texture2D Glow() => Paint("Parlama", 64, d =>
        {
            Color a = new(1, .97f, .86f), b = new(.95f, .8f, .45f), c = new(.45f, .22f, .05f);
            return d < .18f ? Color.Lerp(a, b, d / .18f) : d < .45f ? Color.Lerp(b, c, (d - .18f) / .27f) : Color.Lerp(c, Color.black, Mathf.Clamp01((d - .45f) / .55f));
        });

        internal static Texture2D Disc() => Paint("Gülle", 32, d => new Color(1, 1, 1, Mathf.Clamp01((.9f - d) * 8)));

        internal static Texture2D Paint(string name, int n, System.Func<float, Color> of)
        {
            var pixels = new Color[n * n];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = of(new Vector2(i % n + .5f - n / 2f, i / n + .5f - n / 2f).magnitude / (n / 2f));
            return Make(name, n, pixels);
        }

        static Texture2D Sheet(string name, int cell, int side, int blobs, float spread, float least, float most, System.Func<float, float, Color> of, bool light)
        {
            int n = cell * side;
            var pixels = new Color[n * n];
            var dice = new System.Random(7);
            float Next(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            for (int k = 0; k < side * side; k++)
                for (int i = 0; i < blobs; i++)
                {
                    float a = Next(0, Mathf.PI * 2), far = Next(0, spread), r = Next(least, most), shade = Next(.52f, 1);
                    float cx = cell / 2f + Mathf.Cos(a) * far, cy = cell / 2f + Mathf.Sin(a) * far;
                    for (int y = Mathf.Max(0, (int)(cy - r)); y < Mathf.Min(cell, cy + r); y++)
                        for (int x = Mathf.Max(0, (int)(cx - r)); x < Mathf.Min(cell, cx + r); x++)
                        {
                            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                            if (d >= 1) continue;
                            var c = of(d, shade);
                            ref var p = ref pixels[(k / side * cell + y) * n + k % side * cell + x];
                            if (light)
                            {
                                p += c;
                                continue;
                            }
                            float alpha = c.a + p.a * (1 - c.a);
                            p = alpha > 0 ? (c * c.a + p * (p.a * (1 - c.a))) / alpha : p;
                            p.a = alpha;
                        }
                }
            return Make(name, n, pixels);
        }

        internal static Texture2D Make(string name, int n, Color[] pixels)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
