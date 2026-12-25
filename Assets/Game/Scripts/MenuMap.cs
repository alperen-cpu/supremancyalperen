using System.Collections.Generic;
using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>The tilted map behind the menu, where computers fight a match of their own. It has its own camera; the map of the game rests meanwhile.</summary>
    public class MenuMap
    {
        /// <summary>One army, fleet or flight on the map.</summary>
        class Figure
        {
            public Transform root;
            public SpriteRenderer picture;
            public MeshRenderer shadow;
            public object shown;
            public Icon icon;
            public Vector2 at, from, to;
            public float height, size, fade, turn;
            public bool wanted, left, attacks, own;
        }

        const int Layer = 31, MaxFigures = 10, MaxArrows = 6, ArrowSteps = 24;
        const float Tilt = .86f, FigureSize = 2.9f, Spacing = 3.3f, WallHeight = .16f, GameSecondsPerSecond = 2400;
        const int OrderSea = 0, OrderLand = 1, OrderLine = 5, OrderLight = 10, OrderArrow = 12, OrderFigure = 20;
        static readonly Color Front = Hex("#ff6a3c"), Attack = Hex("#ff5a36"), OwnAttack = Hex("#ffc247"), Spark = Hex("#ffb84a");

        readonly MapData data;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly Shader shader;
        readonly MenuBattle battle;
        readonly GameObject root;
        readonly Camera cam, gameCam;
        readonly int[] owners;
        readonly Color[] now, goal;
        readonly Color[] vertexColors;
        readonly int[] firstVertex;
        readonly Mesh land, arrowMesh, quad;
        readonly MeshFilter countryLine, frontLine, frontGlow;
        readonly Material shadowMaterial, flashMaterial, frontMaterial;
        readonly List<Figure> figures = new();
        readonly List<Vector3> arrowVerts = new();
        readonly List<Vector4> arrowSides = new();
        readonly List<Color> arrowColors = new();
        readonly List<int> arrowTris = new();
        readonly Transform flash;
        readonly List<int> peace = new(), fronts = new();
        readonly float[][] glowPaths;
        readonly int home;
        World seen;
        float nextPick, nextLines, nextFlash = 2, nextFlight, flashAge = 9;
        int wars, linesToBuild;
        bool linesOld, painting = true;

        /// <summary>The screen is wider than tall, so the menu stands on the left.</summary>
        static bool Wide => Screen.width > Screen.height;

        public MenuMap(MapData data, GameSession session, GameArt art, GameAudio sound, Shader shader, Camera gameCam)
        {
            this.data = data;
            this.art = art;
            this.sound = sound;
            this.shader = shader;
            this.gameCam = gameCam;
            battle = new MenuBattle(session, data);
            home = System.Array.FindIndex(data.countries, c => c.code == "TUR");
            root = new GameObject("Menü haritası");
            var eye = new GameObject("Menü kamerası") { layer = Layer };
            eye.transform.SetParent(root.transform, false);
            cam = eye.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#0c161e");
            cam.cullingMask = 1 << Layer;
            cam.allowMSAA = true;
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, Mathf.Sin(Tilt), Mathf.Cos(Tilt)), new Vector3(0, Mathf.Cos(Tilt), -Mathf.Sin(Tilt)));

            quad = Quad();
            Add("Deniz", Sea(), Make(Color.white, vertex: 1), OrderSea);
            Add("Uzak kara", MapMeshes.Fill("Uzak kara", data.backVerts, data.backTris), Make(Hex("#10181c")), OrderSea + 1);

            var shore = new StripBuilder();
            var coast = new StripBuilder();
            var province = new StripBuilder();
            foreach (var b in data.borders)
            {
                province.Add(b.p, -1, 1, false);
                if (b.b != -1) continue;
                shore.Add(StripBuilder.Subdivide(b.p, .1f), 0, 1, false, 12);
                coast.Add(b.p, -1, 1, false);
            }
            var glow = Hex("#4fb2d8");
            Add("Kıyı ışığı", shore.Build("Kıyı ışığı"), Make(Fade(glow, .24f), 21, Fade(glow, 0)), OrderSea + 2);

            owners = new int[data.provinces.Length];
            now = new Color[owners.Length];
            goal = new Color[owners.Length];
            firstVertex = new int[owners.Length + 1];
            land = Land();
            vertexColors = new Color[land.vertexCount];
            for (int p = 0; p < owners.Length; p++) now[p] = goal[p] = ColorOf(owners[p] = data.provinces[p].country);
            Paint();
            Add("Kara kenarı", land, Make(Hex("#070b0e")), OrderLand).transform.localPosition = new Vector3(0, 0, WallHeight);
            Add("Kara", land, Make(Color.white, vertex: 1), OrderLand + 1);
            Add("Eyalet sınırları", province.Build("Eyaletler"), Make(new Color(0, 0, 0, .35f), .6f), OrderLine);
            Add("Kıyılar", coast.Build("Kıyılar"), Make(new Color(140 / 255f, 205 / 255f, 225 / 255f, .6f), .85f), OrderLine + 1);
            countryLine = Add("Ülke sınırları", null, Make(new Color(235 / 255f, 225 / 255f, 190 / 255f, .55f), .85f), OrderLine + 1);
            frontMaterial = Make(Fade(Hex("#ff3b1c"), .8f), 17, Fade(Hex("#ff3b1c"), 0));
            frontGlow = Add("Cephe ışığı", null, frontMaterial, OrderLine + 2);
            frontLine = Add("Cepheler", null, Make(Front, 2), OrderLine + 3);
            Add("Şehirler", Lights(), Make(Color.white, 11, mode: 1, vertex: 1), OrderLight);

            arrowMesh = new Mesh { name = "Oklar" };
            arrowMesh.MarkDynamic();
            Add("Ok ışığı", arrowMesh, Make(new Color(1, 1, 1, .22f), 7.5f, new Color(1, 1, 1, .22f), vertex: 1), OrderArrow);
            Add("Oklar", arrowMesh, Make(Color.white, 3.5f, mode: 2, vertex: 1), OrderArrow + 1);

            shadowMaterial = Make(new Color(0, 0, 0, .38f), mode: 3);
            flashMaterial = Make(Spark, mode: 1);
            flash = Add("Patlama", quad, flashMaterial, OrderLight + 1).transform;
            glowPaths = new float[data.borders.Length][];
            linesOld = true;
        }

        public void Show(bool visible)
        {
            root.SetActive(visible);
            gameCam.enabled = !visible;
        }

        public void Tick(float dt)
        {
            Aim();
            if (!battle.Busy) Look();
            battle.Advance(dt * GameSecondsPerSecond);
            Draw(dt);
        }

        // --- kamera ---

        void Aim()
        {
            float w = Screen.width, h = Mathf.Max(Screen.height, 1), t = Time.unscaledTime;
            bool wide = Wide;
            // Focal length and the place of the looked at point are shares of the screen.
            float focal = wide ? h * 1.667f : h * .92f;
            var middle = wide ? new Vector2(.631f, .444f) : new Vector2(.5f, .65f);
            var target = wide ? new Vector3(4.5f, -6.5f) : new Vector3(7.5f, -5f);
            target += new Vector3(Mathf.Sin(t * .11f) * .5f, Mathf.Sin(t * .07f) * .3f);
            cam.transform.position = target - cam.transform.forward * 37;
            const float near = 1, far = 300;
            var m = Matrix4x4.zero;
            m[0, 0] = 2 * focal / w;
            m[1, 1] = 2 * focal / h;
            m[0, 2] = 1 - 2 * middle.x;
            m[1, 2] = 1 - 2 * middle.y;
            m[2, 2] = -(far + near) / (far - near);
            m[2, 3] = -2 * far * near / (far - near);
            m[3, 2] = -1;
            cam.projectionMatrix = m;
        }

        /// <summary>Not under the menu nor at the rim of the screen.</summary>
        bool InSight(Vector2 at)
        {
            var v = cam.WorldToViewportPoint(at);
            return Wide ? v.x > .43f && v.x < .97f && v.y > .08f && v.y < .86f : v.x > .08f && v.x < .92f && v.y > .47f && v.y < .92f;
        }

        // --- maçı okuma; yalnız maç düşünmezken ---

        void Look()
        {
            var world = battle.World;
            if (seen != world)
            {
                seen = world;
                foreach (var f in figures) f.shown = null;
                nextPick = 0;
                linesOld = true;
            }
            for (int p = 0; p < owners.Length; p++)
            {
                int owner = world.OwnerOf(p);
                if (owner == owners[p]) continue;
                owners[p] = owner;
                goal[p] = ColorOf(owner);
                linesOld = painting = true;
            }
            nextLines -= Time.unscaledDeltaTime;
            if (nextLines <= 0)
            {
                nextLines = .5f;
                // Wars may begin and end without a province changing hands.
                int now = WarsOf(world);
                linesOld |= now != wars;
                wars = now;
                if (linesOld) SortBorders(world);
                linesOld = false;
            }
            nextPick -= Time.unscaledDeltaTime;
            if (nextPick <= 0)
            {
                nextPick = .7f;
                Pick(world);
            }
            foreach (var f in figures)
            {
                if (f.shown is Army a) Follow(world, f, a);
                else if (f.shown is Flight flight) Follow(world, f, flight);
            }
            nextFlash -= Time.unscaledDeltaTime;
            if (nextFlash <= 0 && world.Battles.Count > 0)
            {
                nextFlash = Random.Range(1.5f, 4f);
                var fight = world.Battles[Random.Range(0, world.Battles.Count)];
                if (fight.Armies.Count > 0 && InSight(PointOf(world, fight.Armies[0])))
                {
                    flash.localPosition = PointOf(world, fight.Armies[0]) + Random.insideUnitCircle * .5f;
                    flashAge = 0;
                    sound.PlayFar(Random.Range(.15f, .3f));
                }
            }
        }

        static Vector2 PointOf(World world, Army a)
        {
            var (x, y) = world.PointOf(a);
            return new Vector2((float)(x / GameSession.KilometresPerUnit), (float)(y / GameSession.KilometresPerUnit));
        }

        /// <summary>Chooses few enough figures that none stands on another. Those already shown and those that fight go first.</summary>
        void Pick(World world)
        {
            var wishes = new List<(object who, Vector2 at, float rank)>();
            foreach (var a in world.Forces)
            {
                if (!data.countries[a.Owner].playable) continue;
                var at = PointOf(world, a);
                if (!InSight(at)) continue;
                float rank = Mathf.Min(a.Size, 12) + (a.CountOf(Unit.Tank) > 0 ? 12 : 0);
                if (a.Battle != null) rank += 8;
                if (IsAttack(world, a)) rank += 14;
                if (a.IsFleet || world.Afloat(a)) rank += 14;
                if (figures.Exists(f => f.shown == a)) rank += 10;
                wishes.Add((a, at, rank));
            }
            wishes.Sort((x, y) => y.rank.CompareTo(x.rank));
            var chosen = new List<(object who, Vector2 at)>();
            foreach (var wish in wishes)
            {
                if (chosen.Count >= MaxFigures) break;
                if (!chosen.Exists(c => Vector2.Distance(c.at, wish.at) < Spacing)) chosen.Add((wish.who, wish.at));
            }
            int planes = 0;
            foreach (var f in world.Flights)
            {
                if (f.Phase == FlightPhase.Rearming || planes >= 3 || !InSight(PointOf(world, f).at)) continue;
                planes++;
                chosen.Add((f, default));
                if (!figures.Exists(x => x.shown == f) && Time.unscaledTime > nextFlight)
                {
                    nextFlight = Time.unscaledTime + 25;
                    sound.PlayFlight();
                }
            }
            foreach (var f in figures) f.wanted = f.shown != null && chosen.Exists(c => c.who == f.shown);
            foreach (var (who, _) in chosen)
            {
                if (figures.Exists(f => f.shown == who)) continue;
                var free = figures.Find(f => f.shown == null && f.fade <= 0);
                if (free == null) figures.Add(free = NewFigure());
                free.shown = who;
                free.wanted = true;
            }
        }

        bool IsAttack(World world, Army a) => a.OnRoad && !a.IsFleet && world.AtWar(a.Owner, world.OwnerOf(a.Target));

        void Follow(World world, Figure f, Army a)
        {
            if (!a.Alive)
            {
                f.shown = null;
                return;
            }
            var before = f.at;
            f.at = PointOf(world, a);
            f.attacks = IsAttack(world, a);
            f.own = a.Owner == home;
            var goalAt = data.provinces[a.Target];
            f.to = new Vector2(goalAt.x, goalAt.y);
            f.from = new Vector2(data.provinces[a.Origin].x, data.provinces[a.Origin].y);
            if (f.fade > 0 && Mathf.Abs(f.at.x - before.x) > 1e-4f) f.left = f.at.x < before.x;
            else if (f.fade <= 0) f.left = a.OnRoad && f.to.x < f.at.x;
            bool afloat = world.Afloat(a);
            f.icon = a.IsFleet ? Icon.Warship : afloat ? Icon.Ship : a.CountOf(Unit.Tank) > 0 ? Icon.Tank : a.CountOf(Unit.Artillery) > 0 ? a.OnRoad && a.Battle == null ? Icon.Towed : Icon.Artillery
                : a.CountOf(Unit.AirDefence) > 0 ? Icon.AirDefence : Icon.Infantry;
            f.height = 0;
            f.turn = 0;
            f.size = a.IsFleet || afloat ? FigureSize * 1.12f : FigureSize;
            f.shadow.enabled = !a.IsFleet && !afloat;
        }

        static (Vector2 at, Vector2 way) PointOf(World world, Flight f, MapData data)
        {
            var start = new Vector2(data.provinces[f.Base].x, data.provinces[f.Base].y);
            var end = new Vector2((float)(f.X / GameSession.KilometresPerUnit), (float)(f.Y / GameSession.KilometresPerUnit));
            if (f.Phase == FlightPhase.Back) (start, end) = (end, start);
            return (Vector2.Lerp(start, end, (float)world.ProgressOf(f)), end - start);
        }

        (Vector2 at, Vector2 way) PointOf(World world, Flight f) => PointOf(world, f, data);

        void Follow(World world, Figure f, Flight flight)
        {
            if (!flight.Alive || flight.Phase == FlightPhase.Rearming)
            {
                f.shown = null;
                return;
            }
            var (at, way) = PointOf(world, flight);
            f.at = at;
            f.attacks = false;
            f.left = false;
            f.icon = Icon.Raid;
            f.size = FigureSize * .93f;
            // Rises from its base and comes down again.
            f.height = 2.6f * Mathf.Clamp01(4 * (float)world.ProgressOf(flight) + (flight.Phase == FlightPhase.Back ? 1 : 0)) * (flight.Phase == FlightPhase.Back ? Mathf.Clamp01(4 - 4 * (float)world.ProgressOf(flight)) : 1);
            f.shadow.enabled = true;
            var a = cam.WorldToScreenPoint(at);
            var b = cam.WorldToScreenPoint(at + way.normalized);
            f.turn = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
        }

        // --- çizim ---

        void Draw(float dt)
        {
            if (painting) painting = Repaint(dt);
            else BuildLines();
            foreach (var f in figures)
            {
                bool visible = f.shown != null && f.wanted;
                f.fade = Mathf.MoveTowards(f.fade, visible ? 1 : 0, dt * 2);
                if (f.fade <= 0 && !visible) f.shown = null;
                f.root.gameObject.SetActive(f.fade > 0);
                if (f.fade <= 0) continue;
                f.root.localPosition = f.at;
                int order = OrderFigure + Mathf.RoundToInt((60 - f.at.y + (f.height > 0 ? 200 : 0)) * 8);
                f.picture.sprite = art.Of(f.icon);
                f.picture.flipX = f.left;
                f.picture.color = new Color(1, 1, 1, f.fade);
                f.picture.sortingOrder = order;
                f.shadow.sortingOrder = OrderFigure - 1;
                var p = f.picture.transform;
                p.localScale = Vector3.one * f.size;
                p.localPosition = new Vector3(0, 0, -f.height) + cam.transform.up * (f.size * (f.height > 0 ? 0 : .33f));
                p.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, f.turn);
                f.shadow.transform.localScale = new Vector3(f.size * .4f, f.size * .19f, 1);
            }
            DrawArrows();

            flashAge += dt;
            float light = Mathf.Clamp01(Mathf.Exp(-flashAge * 5) + .5f * Mathf.Exp(-Mathf.Abs(flashAge - .3f) * 12));
            flash.localScale = Vector3.one * (1.2f + flashAge * .8f);
            flash.gameObject.SetActive(light > .01f);
            flashMaterial.color = Fade(Spark, light);
            frontMaterial.color = Fade(Hex("#ff3b1c"), .72f + .16f * Mathf.Sin(Time.unscaledTime * 2.2f));
        }

        void DrawArrows()
        {
            arrowVerts.Clear();
            arrowSides.Clear();
            arrowColors.Clear();
            arrowTris.Clear();
            int count = 0;
            foreach (var f in figures)
            {
                if (!f.attacks || f.fade <= 0 || count >= MaxArrows) continue;
                float length = Vector2.Distance(f.from, f.to);
                if (length < 1) continue;
                count++;
                Arrow(f.from, f.to, length, Fade(f.own ? OwnAttack : Attack, f.fade));
            }
            arrowMesh.Clear();
            if (count == 0) return;
            arrowMesh.SetVertices(arrowVerts);
            arrowMesh.SetUVs(0, arrowSides);
            arrowMesh.SetColors(arrowColors);
            arrowMesh.SetTriangles(arrowTris, 0);
            arrowMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200);
        }

        void Arrow(Vector2 from, Vector2 to, float length, Color color)
        {
            var way = (to - from) / length;
            var side = new Vector2(-way.y, way.x);
            float rise = Mathf.Min(1.4f, length * .22f), head = Mathf.Min(.75f, length * .4f);
            Vector3 At(float s) => (Vector3)(from + way * (length * s)) + Vector3.back * (Mathf.Sin(Mathf.PI * s) * rise);
            int start = arrowVerts.Count;
            float body = 1 - head * .7f / length;
            for (int i = 0; i <= ArrowSteps; i++)
            {
                float s = body * i / ArrowSteps;
                for (int k = -1; k <= 1; k += 2)
                {
                    arrowVerts.Add(At(s));
                    // Dashes run towards the target.
                    arrowSides.Add(new Vector4(side.x * k, side.y * k, k, 100 - s * length));
                    arrowColors.Add(color.linear);
                }
                if (i == ArrowSteps) break;
                int a = start + i * 2;
                foreach (int v in new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }) arrowTris.Add(v);
            }
            start = arrowVerts.Count;
            Vector3 back = At(1 - head / length), neck = At(body);
            foreach (var v in new[] { At(1), back + (Vector3)side * (head * .5f), neck, back - (Vector3)side * (head * .5f) })
            {
                arrowVerts.Add(v);
                arrowSides.Add(new Vector4(0, 0, 0, -1));
                arrowColors.Add(color.linear);
            }
            foreach (int v in new[] { 0, 1, 2, 0, 2, 3 }) arrowTris.Add(start + v);
        }

        /// <summary>Moves the colours of captured provinces towards those of their new owners.</summary>
        bool Repaint(float dt)
        {
            bool moving = false;
            for (int p = 0; p < now.Length; p++)
            {
                if (now[p] == goal[p]) continue;
                now[p] = Color.Lerp(now[p], goal[p], dt * 4);
                if (Mathf.Abs(now[p].r - goal[p].r) + Mathf.Abs(now[p].g - goal[p].g) + Mathf.Abs(now[p].b - goal[p].b) < .01f) now[p] = goal[p];
                else moving = true;
            }
            Paint();
            return moving;
        }

        void Paint()
        {
            for (int p = 0; p < now.Length; p++)
            {
                var color = now[p].linear;
                for (int i = firstVertex[p]; i < firstVertex[p + 1]; i++) vertexColors[i] = color;
            }
            land.SetColors(vertexColors);
        }

        static int WarsOf(World world)
        {
            int sum = 17;
            for (int a = 0; a < world.CountryCount; a++)
                for (int b = 0; b < a; b++) if (world.AtWar(a, b)) sum = sum * 31 + a * 997 + b;
            return sum;
        }

        /// <summary>Decides what each border is now. The meshes follow one per frame, so that no frame has to do it all.</summary>
        void SortBorders(World world)
        {
            peace.Clear();
            fronts.Clear();
            linesToBuild = 3;
            for (int i = 0; i < data.borders.Length; i++)
            {
                var b = data.borders[i];
                if (b.a < 0 || b.b == -1) continue;
                int right = owners[b.a], left = b.b >= 0 ? owners[b.b] : -1;
                if (left == right) continue;
                bool war = left >= 0 && world.AtWar(left, right) && data.countries[left].playable && data.countries[right].playable;
                (war ? fronts : peace).Add(i);
            }
        }

        void BuildLines()
        {
            if (linesToBuild == 0) return;
            linesToBuild--;
            var strip = new StripBuilder();
            if (linesToBuild == 2)
            {
                foreach (int i in fronts)
                {
                    var path = glowPaths[i] ??= StripBuilder.Subdivide(data.borders[i].p, .1f);
                    strip.Add(path, -1, 0, false, 6);
                    strip.Add(path, 0, 1, false, 6);
                }
                Set(frontGlow, strip);
                return;
            }
            foreach (int i in linesToBuild == 1 ? fronts : peace) strip.Add(data.borders[i].p, -1, 1, false);
            Set(linesToBuild == 1 ? frontLine : countryLine, strip);
        }

        static void Set(MeshFilter filter, StripBuilder strip)
        {
            if (filter.sharedMesh) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = strip.IsEmpty ? null : strip.Build(filter.name);
        }

        // --- hazırlık ---

        Color ColorOf(int country)
        {
            var c = data.countries[country];
            ColorUtility.TryParseHtmlString(c.color, out var color);
            float grey = (color.r + color.g + color.b) / 3 * .28f, light = c.playable ? .86f : .5f;
            return new Color((color.r * .72f + grey) * light, (color.g * .72f + grey) * light, (color.b * .72f + grey) * light);
        }

        Mesh Land()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int p = 0; p < data.provinces.Length; p++)
            {
                var province = data.provinces[p];
                int start = firstVertex[p] = verts.Count;
                for (int i = 0; i < province.verts.Length; i += 2) verts.Add(new Vector3(province.verts[i], province.verts[i + 1]));
                foreach (int t in province.tris) tris.Add(start + t);
            }
            firstVertex[^1] = verts.Count;
            var mesh = new Mesh { name = "Menü karası", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.MarkDynamic();
            return mesh;
        }

        static Mesh Sea()
        {
            Color far = Hex("#0a1319").linear, near = Hex("#101f28").linear;
            return new Mesh
            {
                name = "Menü denizi",
                vertices = new Vector3[] { new(-300, 25, .3f), new(300, 25, .3f), new(-300, -30, .3f), new(300, -30, .3f), new(-300, -200, .3f), new(300, -200, .3f) },
                colors = new[] { far, far, near, near, near, near },
                triangles = new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4, 4, 3, 5 }
            };
        }

        Mesh Lights()
        {
            var verts = new List<Vector3>();
            var sides = new List<Vector4>();
            var colors = new List<Color>();
            var tris = new List<int>();
            foreach (var p in data.provinces)
            {
                int start = verts.Count;
                float size = p.capital ? 1.35f : .75f;
                var color = p.capital ? Hex("#ffe7a8") : Fade(Hex("#ffd68c"), .65f);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 * 2 - 1, y = i / 2 * 2 - 1;
                    verts.Add(new Vector3(p.x, p.y));
                    sides.Add(new Vector4(x * size, y * size, x, y));
                    colors.Add(color.linear);
                }
                foreach (int v in new[] { 0, 2, 1, 1, 2, 3 }) tris.Add(start + v);
            }
            var mesh = new Mesh { name = "Şehir ışıkları" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, sides);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            return mesh;
        }

        static Mesh Quad()
        {
            var mesh = new Mesh
            {
                name = "Kare",
                vertices = new Vector3[] { new(-1, -1), new(1, -1), new(-1, 1), new(1, 1) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
            mesh.SetUVs(0, new Vector4[] { new(0, 0, -1, -1), new(0, 0, 1, -1), new(0, 0, -1, 1), new(0, 0, 1, 1) });
            return mesh;
        }

        Figure NewFigure()
        {
            var f = new Figure { root = new GameObject("Birlik").transform };
            f.root.SetParent(root.transform, false);
            f.picture = art.Place(art.Of(Icon.Tank), f.root, Vector2.zero, FigureSize, OrderFigure);
            f.picture.gameObject.layer = Layer;
            f.shadow = Add("Gölge", quad, shadowMaterial, OrderFigure - 1, f.root).GetComponent<MeshRenderer>();
            return f;
        }

        MeshFilter Add(string label, Mesh mesh, Material material, int order, Transform under = null)
        {
            var go = new GameObject(label) { layer = Layer };
            go.transform.SetParent(under ? under : root.transform, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.sortingOrder = order;
            return filter;
        }

        Material Make(Color color, float pixels = 0, Color? edge = null, int mode = 0, float vertex = 0)
        {
            var m = new Material(shader) { color = color };
            m.SetColor("_Edge", edge ?? color);
            m.SetFloat("_Pixels", pixels);
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Vertex", vertex);
            return m;
        }

        static Color Hex(string code) => ColorUtility.TryParseHtmlString(code, out var color) ? color : Color.magenta;

        static Color Fade(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
    }
}
