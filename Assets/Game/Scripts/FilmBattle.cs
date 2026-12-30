using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// One battle of the film from close up: the player's troops come from the upper left, the enemy from the lower right.
    /// Numbers and winner are those of the match; who falls when is told freely. Its camera paints into a picture for the screen.
    /// Places are in points of a picture 1600 by 900, as in the drawing it was made from.
    /// </summary>
    public class FilmBattle
    {
        enum Kind { Soldier, Tank, Gun }

        class Figure
        {
            public Kind kind;
            public bool mine, kneels;
            public int seed, country, shots = -1;
            public Vector2 at;
            public float die = 99, smoke;
            public bool blown;
            public SpriteRenderer picture, turret, flag;
            public float heading, aim, scale, low;
            public Vector2 was;
        }

        const int Layer = 30, OrderGround = -30000, OrderFigure = 1000;
        const float P = BattleEffects.Point, Arrive = .35f, FireFrom = 1.15f, Advance = 3.4f, Hoist = 3.6f;
        const int Columns = 14;
        static readonly Color Burnt = new(.31f, .27f, .24f);

        readonly GameArt art;
        readonly GameAudio sound;
        readonly GameObject root;
        readonly Camera cam;
        readonly BattleEffects effects;
        readonly SpriteRenderer ground;
        readonly List<Figure> all = new();
        readonly List<SpriteRenderer> pool = new();
        readonly Transform pole;
        readonly Mesh cloth;
        readonly MeshRenderer clothRenderer;
        readonly Vector3[] clothVerts = new Vector3[(Columns + 1) * 2];
        RenderTexture picture;
        Scene scene;
        Vector2 stretch;
        int used, shells;
        float last;
        bool cheered;

        public RenderTexture Picture => picture;
        /// <summary>Troops still standing, for the numbers below the picture.</summary>
        public int Mine { get; private set; }
        public int Theirs { get; private set; }

        public FilmBattle(GameArt art, GameAudio sound)
        {
            (this.art, this.sound) = (art, sound);
            root = new GameObject("Film savaşı");
            // Far from the map; only its own camera sees it.
            root.transform.localPosition = new Vector3(300, 0);
            var eye = new GameObject("Film savaşı kamerası");
            eye.transform.SetParent(root.transform, false);
            cam = eye.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << Layer;
            effects = new BattleEffects(root.transform, art, null);
            var land = Sprite.Create(art.Ground, new Rect(0, 0, art.Ground.width, art.Ground.height), new Vector2(.5f, .5f), art.Ground.width, 0, SpriteMeshType.FullRect);
            ground = art.Place(land, root.transform, Vector2.zero, 1, OrderGround);
            pole = new GameObject("Direk").transform;
            pole.SetParent(root.transform, false);
            var stick = art.Place(effects.Dot, pole, Vector2.zero, 1, OrderFigure + 1500);
            stick.color = new Color(.16f, .18f, .19f);
            stick.drawMode = SpriteDrawMode.Simple;
            stick.transform.localScale = new Vector3(13 * P, 262 * P, 1);
            stick.transform.localPosition = new Vector3(0, 125 * P);
            cloth = new Mesh { name = "Film bayrağı" };
            cloth.MarkDynamic();
            var flag = new GameObject("Bayrak");
            flag.transform.SetParent(pole, false);
            flag.AddComponent<MeshFilter>().sharedMesh = cloth;
            clothRenderer = flag.AddComponent<MeshRenderer>();
            clothRenderer.sharedMaterial = art.SpriteMaterial(art.Flag(0).texture);
            clothRenderer.sortingOrder = OrderFigure + 1501;
            foreach (var x in root.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layer;
            root.SetActive(false);
        }

        static float Rnd(float n)
        {
            float v = Mathf.Sin(n * 127.1f + 3.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        static float Smooth(float v) => Mathf.SmoothStep(0, 1, v);

        /// <param name="width">Of the picture on the screen, in pixels.</param>
        public void Open(Scene next, int player, int width, int height, Color tint)
        {
            scene = next;
            Fit(width, height);
            root.SetActive(true);
            effects.Clear();
            all.Clear();
            used = shells = 0;
            last = 0;
            cheered = false;
            ground.color = Color.Lerp(Color.white, tint, .14f);
            Squad(next.Mine, true, player);
            Squad(next.Theirs, false, next.Foe);
            Doom(true, next.Good ? Fallen(next.Mine, next.MineLeft) : 1);
            Doom(false, next.Good ? 1 : Fallen(next.Theirs, next.TheirsLeft));
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
            pole.gameObject.SetActive(false);
            if (next.Taken) Cloth(next.Good ? player : next.Foe);
        }

        public void Close()
        {
            scene = null;
            root.SetActive(false);
            Drop();
        }

        void Drop()
        {
            if (!picture) return;
            cam.targetTexture = null;
            picture.Release();
            Object.Destroy(picture);
            picture = null;
        }

        void Fit(int width, int height)
        {
            float shrink = Mathf.Min(1, 1920f / Mathf.Max(width, height)), a = (float)width / height;
            int w = Mathf.Max(16, (int)(width * shrink)), h = Mathf.Max(16, (int)(height * shrink));
            if (!picture || picture.width != w || picture.height != h)
            {
                Drop();
                picture = new RenderTexture(w, h, 24) { name = "Film savaşı", antiAliasing = 1 };
                cam.targetTexture = picture;
            }
            // Upright screens show a narrower and taller field.
            bool wide = a > 1.1f;
            stretch = wide ? Vector2.one : new Vector2(.6f, 1.45f);
            float half = Mathf.Max(wide ? 450 : 560, (wide ? 760 : 470) / a);
            cam.orthographicSize = half * P;
            ground.transform.localScale = Vector3.one * (Mathf.Max(2 * half * a / 1600, 2 * half / 900) * 1720 * P);
        }

        static float Fallen(int[] sent, int left)
        {
            int sum = sent[0] + sent[1] + sent[2];
            return sum == 0 ? 0 : Mathf.Clamp01((sum - left) / (float)sum);
        }

        /// <summary>Tanks in front, soldiers between them, guns behind.</summary>
        void Squad(int[] n, bool mine, int country)
        {
            int tanks = Mathf.Min(5, n[1]), guns = Mathf.Min(2, n[2]), men = Mathf.Min(14, n[0] * 3);
            float d = mine ? -1 : 1;
            int seed = mine ? 1 : 50;
            for (int i = 0; i < tanks; i++) Add(Kind.Tank, 800 + d * (190 + i % 2 * 165), 455 + d * 30 + (i - (tanks - 1) / 2f) * 112, seed + i);
            for (int i = 0; i < men; i++) Add(Kind.Soldier, 800 + d * (120 + i % 4 * 125) + Rnd(seed + i) * 60, 470 + d * 30 + (i - (men - 1) / 2f) * Mathf.Min(74, 520f / men) + Rnd(seed + i * 5) * 22, seed + 10 + i);
            for (int i = 0; i < guns; i++) Add(Kind.Gun, 800 + d * (500 + i * 60), 440 + d * 70 + (i > 0 ? 130 : -90), seed + 30 + i);

            void Add(Kind kind, float x, float y, int number)
            {
                var f = new Figure { kind = kind, mine = mine, country = country, seed = number, kneels = number % 2 == 1, at = new Vector2((x - 800) * stretch.x, (450 - Mathf.Clamp(y, 235, 735)) * stretch.y) };
                // As large as the pictures of 112, 215 and 190 points they once were.
                (f.scale, f.low) = kind == Kind.Soldier ? (LiveUnits.ManScale * 1.7f, LiveUnits.ManLow * 1.7f) : kind == Kind.Tank ? (LiveUnits.TankScale * 1.22f, LiveUnits.TankLow * 1.22f) : (LiveUnits.GunScale * 1.46f, LiveUnits.GunLow * 1.46f);
                f.heading = f.aim = mine ? -.5f : Mathf.PI - .5f;
                f.picture = Take(f.scale);
                if (kind == Kind.Tank) f.turret = Take(f.scale);
                if (kind != Kind.Soldier)
                {
                    f.flag = Take(34);
                    f.flag.sprite = art.Flag(country);
                }
                all.Add(f);
            }
        }

        SpriteRenderer Take(float size)
        {
            if (used == pool.Count)
            {
                var fresh = art.Place(art.Of(Icon.Stand), root.transform, Vector2.zero, 1, OrderFigure);
                fresh.gameObject.layer = Layer;
                pool.Add(fresh);
            }
            var r = pool[used++];
            r.enabled = true;
            art.Undress(r, false);
            r.flipX = false;
            r.color = Color.white;
            r.transform.localScale = Vector3.one * (size * P);
            r.transform.localRotation = Quaternion.identity;
            return r;
        }

        /// <summary>Decides who falls, and when.</summary>
        void Doom(bool mine, float share)
        {
            var side = all.FindAll(f => f.mine == mine);
            side.Sort((a, b) => Rnd(a.seed).CompareTo(Rnd(b.seed)));
            int n = share >= 1 ? side.Count : Mathf.Min(side.Count - 1, Mathf.RoundToInt(side.Count * share));
            for (int i = 0; i < n; i++) side[i].die = 1.5f + i * (2.1f / n);
        }

        Figure Foe(Figure f, int number, float now)
        {
            int count = 0;
            foreach (var x in all) if (x.mine != f.mine && now < x.die) count++;
            if (count == 0) return null;
            int pick = (int)(Rnd(number * 13 + f.seed) * count);
            foreach (var x in all) if (x.mine != f.mine && now < x.die && pick-- == 0) return x;
            return null;
        }

        /// <summary>Runs in from the edge, holds its ground, and the winners go on at the end.</summary>
        Vector2 PlaceOf(Figure f, float now, out bool moves)
        {
            float d = f.mine ? -1 : 1, m = 1 - Smooth((now - Arrive - Rnd(f.seed) * .25f) / 1.05f);
            float on = f.mine == scene.Good && f.kind != Kind.Gun && now < f.die ? Smooth((now - Advance) / 1.2f) * 130 : 0;
            moves = m > 0 && m < 1 || on > 0 && on < 129;
            return f.at + new Vector2(d * m * 430 * stretch.x - d * on * stretch.x, -d * m * 230 + d * on * .45f);
        }

        /// <param name="now">Seconds since the scene began.</param>
        public void Draw(float now)
        {
            float dt = Mathf.Clamp(now - last, 0, .1f), shake = 0;
            last = now;
            foreach (var f in all) if (f.kind != Kind.Soldier && now > f.die && now < f.die + .4f) shake += 1 - (now - f.die) / .4f;
            shake = Mathf.Min(shake, 2);
            cam.transform.localPosition = new Vector3(Mathf.Sin(now * 61) * 9 * shake * P, Mathf.Cos(now * 53) * 7 * shake * P, -10);
            ground.transform.localPosition = new Vector3(-now * 5 * P, now * 3 * P);
            foreach (var f in all) Draw(f, now, dt);
            Count(now);

            // Shells fall all around.
            while (shells < 5 && now > 1.3f + shells * .52f)
            {
                var at = new Vector2((420 + Rnd(shells * 9 + scene.Province) * 760 - 800) * stretch.x, (450 - 310 - Rnd(shells * 4 + scene.Province) * 380) * stretch.y);
                effects.Hit(at * P, .95f);
                Noise(BattleSound.Gun, at);
                shells++;
            }
            if (!scene.Taken) return;
            float up = Smooth((now - Hoist) / .55f);
            if (pole.gameObject.activeSelf != up > 0) pole.gameObject.SetActive(up > 0);
            if (up <= 0) return;
            if (!cheered)
            {
                cheered = true;
                sound.PlayResult(scene.Good);
            }
            pole.localPosition = new Vector3((scene.Good ? 130 : -190) * stretch.x * P, -190 * P);
            pole.localScale = new Vector3(1, up, 1);
            Wave(now);
        }

        void Draw(Figure f, float now, float dt)
        {
            float d = f.mine ? -1 : 1, since = now - f.die;
            var at = PlaceOf(f, now, out bool moves);
            bool dead = since > 0;
            float every = f.kind == Kind.Soldier ? .34f : f.kind == Kind.Tank ? 1.05f : 1.35f, beat = now / every + Rnd(f.seed);
            float after = (beat - Mathf.Floor(beat)) * every;
            bool fires = !dead && now > FireFrom;
            if (fires && (int)beat != f.shots)
            {
                f.shots = (int)beat;
                var foe = Foe(f, f.shots, now);
                if (foe == null) fires = false; else Shoot(f, at, foe, now, d);
            }
            f.picture.sortingOrder = OrderFigure + Mathf.RoundToInt(450 - at.y);
            var feet = at - new Vector2(0, f.low);
            if (!dead)
            {
                // Guns point at the next one to be shot at.
                var next = Foe(f, (int)beat + 1, now);
                float to = next != null ? LiveUnits.Heading(PlaceOf(next, now, out _) - at) : f.heading;
                var way = at - f.was;
                f.was = at;
                if (moves && dt > 0 && way.sqrMagnitude is > .01f and < 10000) f.heading = LiveUnits.Turn(f.heading, LiveUnits.Heading(way), dt * 7);
                else if (f.kind != Kind.Tank && next != null) f.heading = LiveUnits.Turn(f.heading, to, dt * 7);
                f.aim = LiveUnits.Turn(f.aim, to, dt * 4);
            }
            if (f.kind == Kind.Soldier)
            {
                if (dead) art.Live(f.picture, Pose.Fall, (int)(since / .13f), f.heading, f.country, false);
                else if (moves) art.Live(f.picture, Pose.Run, (int)((now * 1.9f + Rnd(f.seed)) * 8) % 8, f.heading, f.country, false);
                else art.Live(f.picture, f.kneels ? Pose.Kneel : Pose.Stand, fires && after < .06f ? 1 : 0, f.heading, f.country, false);
                f.picture.transform.localPosition = feet * P;
                f.picture.color = new Color(1, 1, 1, dead ? (1 - .35f * Smooth(since)) * (1 - Smooth((since - 1.6f) / .8f)) : 1);
                return;
            }
            f.flag.enabled = !dead;
            if (dead)
            {
                f.picture.color = Burnt;
                if (f.turret)
                {
                    // The blast throws the turret off its ring.
                    art.Live(f.turret, Pose.Turret, 0, f.aim + .45f, f.country, false);
                    f.turret.color = Burnt;
                    f.turret.sortingOrder = f.picture.sortingOrder;
                    f.turret.transform.localPosition = new Vector3(feet.x - 6, feet.y + 3, -20) * P;
                    f.picture.transform.localPosition = feet * P;
                }
                else
                {
                    art.Undress(f.picture, false);
                    f.picture.sprite = art.Of(f.mine ? Icon.Artillery : Icon.ArtilleryBack);
                    f.picture.transform.localScale = Vector3.one * (190 * P);
                    f.picture.transform.localPosition = at * P;
                }
                if (!f.blown)
                {
                    f.blown = true;
                    effects.Blast((at + new Vector2(0, 20)) * P);
                    effects.After(at * P);
                    Noise(BattleSound.Blast, at);
                }
                effects.Burn((at + new Vector2(0, 14)) * P, dt, 1);
                return;
            }
            // The shot throws it back a little.
            var kick = f.turret && fires && f.shots >= 0 ? LiveUnits.At(f.aim, -9 * (1 - Smooth(after / .22f))) : Vector2.zero;
            if (f.turret)
            {
                art.Live(f.picture, Pose.Hull, 0, f.heading, f.country, false);
                art.Live(f.turret, Pose.Turret, fires && after < .2f ? 1 : 0, f.aim, f.country, false);
                f.turret.sortingOrder = f.picture.sortingOrder;
                f.turret.transform.localPosition = new Vector3(feet.x + kick.x, feet.y + kick.y, -20) * P;
            }
            else art.Live(f.picture, Pose.Gun, fires ? LiveUnits.Crew(after, every - after) : 0, f.heading, f.country, false);
            f.picture.transform.localPosition = (feet + kick) * P;
            f.flag.sortingOrder = f.picture.sortingOrder + 1;
            f.flag.transform.localPosition = (at + new Vector2(-d * -18, f.kind == Kind.Tank ? 77 : 68)) * P;
            if (!moves) return;
            f.smoke += dt * 14;
            for (; f.smoke > 1; f.smoke--) effects.Dust((at + new Vector2(d * 80, -34)) * P, 1, 34);
        }

        void Shoot(Figure f, Vector2 at, Figure foe, float now, float d)
        {
            bool man = f.kind == Kind.Soldier;
            var from = at - new Vector2(0, f.low) + (man ? LiveUnits.ManMuzzle(f.heading, f.kneels) : f.turret ? LiveUnits.TankMuzzle(f.aim) : LiveUnits.GunMuzzle(f.heading)) * f.scale;
            var to = PlaceOf(foe, now, out _) + new Vector2((Rnd(f.shots) - .5f) * 50, (Rnd(f.shots + 4) - .5f) * 40);
            effects.Tracer(from * P, to * P, man);
            effects.Flash(from * P, man ? 40 : 150, man ? .07f : .13f);
            if (man)
            {
                if (f.shots % 3 == 0) effects.Dust(to * P, 1, 20);
                Noise(BattleSound.Rifle, at);
                return;
            }
            effects.Smoke(from * P, 2, false, 42, 16, 1, .4f);
            effects.Hit(to * P, .5f);
            Noise(f.kind == Kind.Tank ? BattleSound.Tank : BattleSound.Gun, at);
        }

        void Noise(BattleSound what, Vector2 at) => sound.PlayBattle(what, Mathf.Clamp(at.x / 700, -1, 1));

        /// <summary>The numbers fall with the figures and end at what the match says.</summary>
        void Count(float now)
        {
            Mine = Left(scene.Mine, scene.MineLeft, true);
            Theirs = Left(scene.Theirs, scene.TheirsLeft, false);
            int Left(int[] sent, int left, bool mine)
            {
                int doomed = 0, gone = 0;
                foreach (var f in all)
                {
                    if (f.mine != mine || f.die > 90) continue;
                    doomed++;
                    if (now > f.die) gone++;
                }
                float q = doomed > 0 ? (float)gone / doomed : Mathf.InverseLerp(1.5f, 3.6f, now);
                return Mathf.RoundToInt(Mathf.Lerp(sent[0] + sent[1] + sent[2], left, q));
            }
        }

        // ---- The flag over the taken town ----

        void Cloth(int country)
        {
            var sprite = art.Flag(country);
            var r = sprite.rect;
            float w = sprite.texture.width, h = sprite.texture.height;
            var uvs = new Vector2[clothVerts.Length];
            var tris = new int[Columns * 6];
            for (int i = 0; i <= Columns; i++)
            {
                float u = Mathf.Lerp(r.xMin + .5f, r.xMax - .5f, i / (float)Columns) / w;
                uvs[i * 2] = new Vector2(u, (r.yMin + .5f) / h);
                uvs[i * 2 + 1] = new Vector2(u, (r.yMax - .5f) / h);
                if (i == Columns) break;
                int a = i * 2, t = i * 6;
                (tris[t], tris[t + 1], tris[t + 2], tris[t + 3], tris[t + 4], tris[t + 5]) = (a, a + 1, a + 2, a + 2, a + 1, a + 3);
            }
            var white = new Color[clothVerts.Length];
            System.Array.Fill(white, Color.white);
            cloth.Clear();
            Wave(0);
            cloth.SetUVs(0, uvs);
            cloth.colors = white;
            cloth.SetTriangles(tris, 0);
        }

        void Wave(float now)
        {
            for (int i = 0; i <= Columns; i++)
            {
                float k = i / (float)Columns, x = 5 + k * 168, y = 250 - Mathf.Sin(now * 7 - k * 10) * k * 10;
                clothVerts[i * 2] = new Vector3(x, y - 124) * P;
                clothVerts[i * 2 + 1] = new Vector3(x, y) * P;
            }
            cloth.vertices = clothVerts;
            cloth.bounds = new Bounds(Vector3.zero, Vector3.one * 10);
        }
    }
}
