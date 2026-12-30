using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>
    /// Leads a beginner to a first conquest: a hand shows where to touch, everything else is dark and does nothing.
    /// The player really plays; the guide only watches the match to see when a step is done.
    /// </summary>
    public class FirstMatch
    {
        enum Step { Choose, Give, City, Build, Built, Neighbour, War, Declared, March, Watch, Done }

        const float K = FacePaint.K, MarchSeconds = 4.5f, BattleHours = 2400, Patience = 45, CheerSeconds = 5, GlideSeconds = .7f;
        const string Key = "rehber";

        readonly GameHud hud;
        readonly VisualElement root, bar, card, pill, over;
        readonly Label words;
        readonly Button skip;
        readonly GameSession session;
        readonly MapView map;
        readonly MapCamera mapCamera;
        readonly Camera cam;
        readonly GeneralDock dock;
        readonly GeneralChoice choice;
        readonly CityPanel panel;
        readonly GameAudio sound;
        readonly GuideVeil veil;
        readonly GuideMarks marks;
        readonly List<Hole> holes = new();

        Step step;
        float since, wrongAt = -9, usual, glideAt = -9, zoomFrom, zoomTo;
        double march;
        Vector2 from, to;
        Army army;
        int target = -1, city = -1;

        public bool On { get; private set; }
        /// <summary>Whether something on the map may be dragged.</summary>
        public bool MayGrab => !On || step == Step.March;

        /// <summary>The next new match begins with the guide. True until it has been seen or skipped once.</summary>
        public static bool Wanted
        {
            get => PlayerPrefs.GetInt(Key, 0) == 0;
            set
            {
                PlayerPrefs.SetInt(Key, value ? 0 : 1);
                PlayerPrefs.Save();
            }
        }

        public FirstMatch(GameHud hud, VisualElement root, GameSession session, MapView map, MapCamera mapCamera, GeneralDock dock, GeneralChoice choice, CityPanel panel, GameAudio sound)
        {
            (this.hud, this.root, this.session, this.map, this.mapCamera) = (hud, root, session, map, mapCamera);
            (this.dock, this.choice, this.panel, this.sound) = (dock, choice, panel, sound);
            cam = mapCamera.GetComponent<Camera>();
            card = root.Q("card");
            bar = root.Q(className: "top");
            // Below what a finger drags along, above everything it could touch.
            veil = new GuideVeil(holes);
            veil.RegisterCallback<PointerDownEvent>(_ => Wrong());
            root.Insert(root.IndexOf(root.Q("screen")) + 1, veil);
            over = UiParts.Box(null, "guide");
            root.Insert(root.IndexOf(root.Q("menu")), over);
            over.Add(marks = new GuideMarks(holes));
            pill = UiParts.Box(over, "guide-pill");
            words = UiParts.Text(pill, "", "guide-words");
            skip = new Button(End) { text = "Geç" };
            skip.AddToClassList("film-skip");
            over.Add(skip);
            UiParts.Show(veil, false);
            UiParts.Show(over, false);
        }

        World World => session.World;
        int Player => session.Player;

        public void Begin()
        {
            On = true;
            usual = session.Speed;
            UiParts.Show(veil, true);
            UiParts.Show(over, true);
            Go(Step.Choose);
        }

        void End()
        {
            if (!On) return;
            if (step == Step.Watch) hud.SetSpeed(usual);
            On = false;
            Wanted = false;
            UiParts.Show(veil, false);
            UiParts.Show(over, false);
        }

        void Wrong()
        {
            if (holes.Count > 0) wrongAt = Time.unscaledTime;
        }

        // ---- What the player does ----

        /// <summary>A tap on the map, which the veil lets through only where it is wanted.</summary>
        public void Tapped()
        {
            if (step == Step.City) hud.Select(city);
            else if (step == Step.Neighbour) hud.Select(target);
        }

        public bool MayGive(Army a) => !On || a == army;

        /// <summary>Whether this is the march the guide asks for; any other one is not sent.</summary>
        public bool MayMarch(Army a, int goal)
        {
            if (!On || step == Step.March && a == army && goal == target) return true;
            Wrong();
            return false;
        }

        // ---- The steps ----

        void Go(Step next)
        {
            step = next;
            since = Time.unscaledTime;
            switch (step)
            {
                case Step.Give:
                    if (!Aim()) { End(); return; }
                    Frame();
                    break;
                case Step.City:
                    city = CityToBuild();
                    if (city < 0) { Go(Step.Neighbour); return; }
                    Frame(city);
                    break;
                case Step.Neighbour:
                    hud.Select(-1);
                    if (!Aim()) { End(); return; }
                    Frame();
                    break;
                case Step.March:
                    hud.Select(-1);
                    Frame();
                    break;
                case Step.Watch:
                    // Nobody wants to wait for hours the first time.
                    hud.SetSpeed(Mathf.Max(usual, (float)march / MarchSeconds));
                    break;
                case Step.Done:
                    hud.SetSpeed(usual);
                    sound.PlayStar();
                    break;
            }
        }

        /// <summary>Looks for a neutral neighbour that the army beats for sure.</summary>
        bool Aim()
        {
            if (army != null && army.Alive && target >= 0 && Neutral(World.OwnerOf(target)) && army.Owner == Player && !army.OnRoad) return true;
            return World.EasyTarget(Player, Neutral, out army, out target, out _);
        }

        bool Neutral(int country) => !map.Data.countries[country].playable;

        /// <summary>The nearest own town without barracks, not the one the army covers.</summary>
        int CityToBuild()
        {
            int best = -1;
            float near = float.MaxValue;
            for (int p = 0; p < World.ProvinceCount; p++)
            {
                if (World.OwnerOf(p) != Player || p == army.From || World.LevelOf(p, Building.Barracks) > 0 || World.ConstructionOf(p).Active) continue;
                float d = Vector2.Distance(map.PointOf(p), map.PointOf(army.From));
                if (d < near) (best, near) = (p, d);
            }
            return best;
        }

        public void Tick()
        {
            if (!On) return;
            float t = Time.unscaledTime - since;
            if (World.Winner >= 0 || World.HasFallen(Player)) { End(); return; }
            switch (step)
            {
                case Step.Choose:
                    if (choice.IsOpen || choice.Coming != null || t < 1) break;
                    if (World.GeneralsOf(Player).Count > 0) Go(Step.Give);
                    else if (t > 4) End();
                    break;
                case Step.Give:
                    if (army.General != null) Go(Step.City);
                    break;
                case Step.City:
                    if (hud.Selected == city) Go(Step.Build);
                    break;
                case Step.Build:
                    if (World.ConstructionOf(city).Active || !panel.CanBuild(Building.Barracks) && t > 1) Go(Step.Built);
                    else if (hud.Selected != city) Go(Step.City);
                    break;
                case Step.Built:
                    if (t > 1.7f) Go(Step.Neighbour);
                    break;
                case Step.Neighbour:
                    if (hud.Selected == target) Go(Step.War);
                    break;
                case Step.War:
                    if (World.AtWar(Player, World.OwnerOf(target))) Go(Step.Declared);
                    else if (hud.Selected != target) Go(Step.Neighbour);
                    break;
                case Step.Declared:
                    if (t > 1.1f) Go(Step.March);
                    break;
                case Step.March:
                    if (!army.OnRoad) break;
                    march = World.Foresee(Player, army, target, null, out var f) == CommandResult.Ok ? f.Seconds : 6 * World.Hour;
                    Go(Step.Watch);
                    break;
                case Step.Watch:
                    if (World.OwnerOf(target) == Player) { Go(Step.Done); break; }
                    if (!army.Alive || t > Patience) { End(); return; }
                    float speed = army.Battle != null ? BattleHours : Mathf.Max(usual, (float)march / MarchSeconds);
                    if (session.Speed != speed) hud.SetSpeed(speed);
                    if (to != map.PointOf(target) && t > .8f) Glide(map.PointOf(target), 4.6f);
                    break;
                case Step.Done:
                    if (t > CheerSeconds) { End(); return; }
                    break;
            }
            Move();
            Show();
        }

        // ---- The map comes along ----

        /// <summary>The army and its goal, and this province, away from the edges.</summary>
        void Frame(int also = -1)
        {
            Vector2 a = MapTurn.In(map.HandleOf(army)), min = a, max = a;
            void Add(Vector2 p) => (min, max) = (Vector2.Min(min, MapTurn.In(p)), Vector2.Max(max, MapTurn.In(p)));
            if (also >= 0) Add(map.PointOf(also)); else if (step != Step.Give) Add(map.PointOf(target));
            var half = (max - min) / 2;
            Glide(MapTurn.Out((min + max) / 2), Mathf.Max(6, half.y / .5f, half.x / (.5f * cam.aspect)));
        }

        void Glide(Vector2 point, float zoom)
        {
            (from, zoomFrom) = (cam.transform.position, cam.orthographicSize);
            (to, zoomTo) = (point, zoom);
            glideAt = Time.unscaledTime;
        }

        void Move()
        {
            float k = (Time.unscaledTime - glideAt) / GlideSeconds;
            if (k > 1.2f || mapCamera.Busy) return;
            k = Mathf.SmoothStep(0, 1, k);
            mapCamera.LookAt(Vector2.Lerp(from, to, k), Mathf.Lerp(zoomFrom, zoomTo, k));
        }

        // ---- What it shows ----

        Vector2 Place(Vector2 point) => root.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, point, cam));

        void Round(Vector2 at, float radius) => holes.Add(new Hole { at = at, radius = radius * K });

        void Box(Rect r)
        {
            var at = root.WorldToLocal(r.position);
            if (r.width > 0) holes.Add(new Hole { box = new Rect(at, r.size), at = at + r.size / 2 });
        }

        void Show()
        {
            float t = Time.unscaledTime - since;
            bool dragging = dock.Dragging || mapCamera.Holding;
            string say = "";
            float high = -1;
            holes.Clear();
            // While the map still glides there is nothing to touch.
            bool still = Time.unscaledTime - glideAt > GlideSeconds;
            if (still || step == Step.Build || step == Step.War)
                switch (step)
                {
                    case Step.Choose:
                        if (choice.IsOpen) foreach (var r in choice.Cards) Box(r);
                        break;
                    case Step.Give:
                        Round(dock.PlaceOf(0), 58);
                        Round(Place(map.HandleOf(army)), 78);
                        (say, high) = ("Generali orduya sürükle", root.layout.height * .83f);
                        break;
                    case Step.City:
                        Round(Place(map.PointOf(city)), 80);
                        say = "Şehrine dokun";
                        break;
                    case Step.Build:
                        Box(panel.Next(Building.Barracks));
                        say = "Kışla kur";
                        break;
                    case Step.Neighbour:
                        Round(Place(map.PointOf(target)), 64);
                        say = "Komşuna dokun";
                        break;
                    case Step.War:
                        Box(hud.WarBounds);
                        (say, high) = ("Savaş ilan et", CardTop);
                        break;
                    case Step.March:
                        Round(Place(map.HandleOf(army)), 74);
                        Round(Place(map.PointOf(target)), 74);
                        say = "Orduyu düşmana sürükle";
                        break;
                }
            bool drags = step == Step.Give || step == Step.March, cards = step == Step.Choose;
            // The forecast beside the finger takes over from the words.
            if (step == Step.March && dragging) say = "";
            veil.Dim = cards || holes.Count == 0 ? 0 : Mathf.SmoothStep(0, 1, t / .35f) * .6f;
            veil.MarkDirtyRepaint();
            UiParts.Show(veil, step != Step.Done);
            UiParts.Show(skip, step != Step.Done);

            marks.Time = t;
            marks.Wrong = Time.unscaledTime - wrongAt < .5f;
            marks.All = cards;
            marks.Lit = drags && dragging ? 1 : 0;
            marks.Drags = drags;
            marks.Hand = holes.Count > 0 && !dragging && !(drags && dock.Pressed);
            marks.Stars = step == Step.Done ? -1 : step switch { Step.Choose => 0, Step.Give => 1, Step.City or Step.Build or Step.Built => 2, Step.Neighbour or Step.War or Step.Declared => 3, _ => 4 };
            marks.Pulse = step == Step.Built ? Place(map.PointOf(city)) : null;
            marks.Party = step == Step.Done ? Place(map.PointOf(target)) : null;
            // Below the bars with the clock and the stock.
            marks.Top = root.WorldToLocal(bar.worldBound.max).y;
            float top = marks.Top + 14, right = root.Q("screen").resolvedStyle.paddingRight + 24;
            // Beside the city's sheet and under the stars, where that sheet stands at the top right.
            var sheet = panel.Box.worldBound;
            if (panel.IsOpen && sheet.yMin < top + 62) (top, right) = (top + 90, root.worldBound.xMax - sheet.xMin + 16);
            skip.style.top = top;
            skip.style.right = right;
            marks.MarkDirtyRepaint();
            Say(say, drags, high);
            var done = marks.Party.HasValue ? Mathf.SmoothStep(0, 1, (t - .7f) / .4f) * (1 - Mathf.SmoothStep(0, 1, (t - CheerSeconds + .5f) / .4f)) : 0;
            marks.Cheer.style.opacity = done;
        }

        float CardTop => root.WorldToLocal(card.worldBound.position).y - 60 * K;

        void Say(string text, bool drags, float high)
        {
            UiParts.Show(pill, text != "" && holes.Count > 0);
            if (text == "" || holes.Count == 0) return;
            if (words.text != text) words.text = text;
            Vector2 a = holes[0].at, at = drags ? new Vector2((a.x + holes[1].at.x) / 2 + 60 * K, Mathf.Min(a.y, holes[1].at.y) - 150 * K) : new Vector2(a.x, a.y - holes[0].radius - 70 * K);
            if (high >= 0) at.y = high;
            float w = pill.layout.width / 2 + 20, width = root.layout.width, height = root.layout.height;
            // Not on the stars at the top.
            pill.style.left = Mathf.Clamp(at.x, w, Mathf.Max(w, width - w));
            pill.style.top = Mathf.Clamp(at.y, marks.Top + 130, height - 110 * K);
        }
    }

    /// <summary>A place where a touch goes through: a circle, or a box when that has a size.</summary>
    public struct Hole
    {
        public Vector2 at;
        public float radius;
        public Rect box;

        public bool Has(Vector2 p) => radius > 0 ? Vector2.Distance(p, at) < radius * 1.1f : box.Contains(p);
    }

    /// <summary>The dark over everything that is not wanted now. It takes the touches there, too.</summary>
    public class GuideVeil : VisualElement
    {
        readonly List<Hole> holes;
        public float Dim;

        public GuideVeil(List<Hole> holes)
        {
            this.holes = holes;
            AddToClassList("guide");
            generateVisualContent += Draw;
        }

        public override bool ContainsPoint(Vector2 p)
        {
            if (!base.ContainsPoint(p)) return false;
            foreach (var h in holes) if (h.Has(p)) return false;
            return true;
        }

        void Draw(MeshGenerationContext context)
        {
            if (Dim <= 0) return;
            var p = context.painter2D;
            Rect r = contentRect;
            p.fillColor = new Color(6 / 255f, 9 / 255f, 11 / 255f, Dim);
            p.BeginPath();
            GuideMarks.Box(p, r, 0);
            foreach (var h in holes)
                if (h.radius > 0)
                {
                    p.MoveTo(h.at + new Vector2(h.radius, 0));
                    p.Arc(h.at, h.radius, 0, 360);
                    p.ClosePath();
                }
                else GuideMarks.Box(p, h.box, 10 * FacePaint.K);
            p.Fill(FillRule.OddEven);
        }
    }

    /// <summary>Rings, the hand, the five stars and the confetti of the guide.</summary>
    public class GuideMarks : VisualElement
    {
        const float K = FacePaint.K;
        static readonly Color Ink = GeneralText.Hex(0x1b1d1a);
        static readonly Color[] Paper = { GeneralText.Hex(0xffd668), GeneralText.Hex(0xe3a92f), GeneralText.Hex(0xd8301f), GeneralText.Hex(0xfff4d8) };

        readonly List<Hole> holes;
        public float Time, Top;
        public bool Wrong, All, Drags, Hand;
        public int Lit, Stars;
        public Vector2? Pulse, Party;
        public readonly VisualElement Cheer;

        public GuideMarks(List<Hole> holes)
        {
            this.holes = holes;
            pickingMode = PickingMode.Ignore;
            AddToClassList("guide");
            generateVisualContent += Draw;
            Cheer = UiParts.Box(this, "guide-cheer");
            Cheer.generateVisualContent += Band;
            UiParts.Text(Cheer, "İlk toprağın!", "guide-cheer-text");
            Cheer.style.opacity = 0;
        }

        /// <summary>A pointing hand, the tip of the finger at the origin. In straight pieces: filled curves tear.</summary>
        static readonly List<Vector2> Outline = Trace(new float[] { -13, -4, 0, -4, 13, -4, 13, 14, 13, 38, 13, 62, 15, 54, 25, 55, 36, 56, 37, 68, 41, 60, 50, 62, 60, 64, 60, 76, 65, 70, 72, 73, 81, 77, 80, 90,
            78, 106, 77, 122, 74, 142, 60, 152, 31, 152, 2, 152, -8, 142, -20, 124, -31, 109, -42, 94, -48, 82, -38, 77, -29, 73, -21, 82, -17, 87, -13, 92, -13, 53, -13, 14 });

        /// <param name="xy">Bend and end of one curve after the other; the last ends where the first begins.</param>
        static List<Vector2> Trace(float[] xy)
        {
            var points = new List<Vector2>();
            var a = new Vector2(xy[^2], xy[^1]);
            for (int i = 0; i < xy.Length; i += 4)
            {
                Vector2 bend = new(xy[i], xy[i + 1]), b = new(xy[i + 2], xy[i + 3]);
                bool straight = Mathf.Abs((bend.x - a.x) * (b.y - a.y) - (bend.y - a.y) * (b.x - a.x)) < 12;
                int n = straight ? 1 : 7;
                for (int k = 1; k <= n; k++) points.Add(Vector2.Lerp(Vector2.Lerp(a, bend, k / (float)n), Vector2.Lerp(bend, b, k / (float)n), k / (float)n));
                a = b;
            }
            return points;
        }

        static float Smooth(float v) => Mathf.SmoothStep(0, 1, v);

        public static void Box(Painter2D p, Rect r, float round)
        {
            p.MoveTo(new Vector2(r.xMin + round, r.yMin));
            p.LineTo(new Vector2(r.xMax - round, r.yMin));
            p.QuadraticCurveTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + round));
            p.LineTo(new Vector2(r.xMax, r.yMax - round));
            p.QuadraticCurveTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - round, r.yMax));
            p.LineTo(new Vector2(r.xMin + round, r.yMax));
            p.QuadraticCurveTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - round));
            p.LineTo(new Vector2(r.xMin, r.yMin + round));
            p.QuadraticCurveTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + round, r.yMin));
            p.ClosePath();
        }

        static void Band(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Color full = new(58 / 255f, 44 / 255f, 14 / 255f, .95f), none = full;
            none.a = 0;
            float quarter = r.width / 4;
            FacePaint.Quad(context, new Rect(r.xMin, r.yMin, quarter, r.height), none, full, full, none);
            FacePaint.Quad(context, new Rect(r.xMin + quarter, r.yMin, 2 * quarter, r.height), full, full, full, full);
            FacePaint.Quad(context, new Rect(r.xMax - quarter, r.yMin, quarter, r.height), full, none, none, full);
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            float now = UnityEngine.Time.unscaledTime, beat = .5f + .5f * Mathf.Sin(now * 5);
            for (int i = 0; i < holes.Count; i++)
            {
                if (!All && i != Lit) continue;
                var h = holes[i];
                p.strokeColor = Wrong ? GeneralText.Hex(0xff6a4a) : new Color(1, 214 / 255f, 104 / 255f, .55f + .45f * beat);
                p.lineWidth = (5 + 2 * beat + (Wrong ? 4 : 0)) * K;
                p.BeginPath();
                if (h.radius > 0) p.Arc(h.at, h.radius + (5 + 4 * beat) * K, 0, 360);
                else Box(p, new Rect(h.box.x - 5, h.box.y - 5, h.box.width + 10, h.box.height + 10), 12 * K);
                p.ClosePath();
                p.Stroke();
            }
            if (Pulse is { } spot && Time < 1.5f)
                FacePaint.Circle(p, spot, Mathf.Lerp(30, 90, Smooth(Time / .8f)) * K, 8 * K, new Color(1, 214 / 255f, 104 / 255f, 1 - Smooth(Time / 1.4f)));
            if (Hand && holes.Count > 0) Show(p);
            if (Party is { } at) Confetti(p, at);
            if (Stars < 0) return;
            float middle = contentRect.width / 2, y = Top + 14 + 31;
            p.fillColor = new Color(16 / 255f, 19 / 255f, 20 / 255f, .86f);
            p.BeginPath();
            Box(p, new Rect(middle - 140 * K, y - 27 * K, 280 * K, 54 * K), 25 * K);
            p.Fill();
            for (int i = 0; i < 5; i++)
                FacePaint.Star(p, new Vector2(middle + (i - 2) * 48 * K, y), (i == Stars ? 17 + 2 * Mathf.Sin(now * 5) : 14) * K, i < Stars ? GeneralText.Gold : GeneralText.Hex(i == Stars ? 0xfff1c4 : 0x4b5254));
        }

        /// <summary>It comes, presses, drags along when that is wanted, and lets go; again and again.</summary>
        void Show(Painter2D p)
        {
            float h = Mathf.Repeat(Time, Drags ? 3.4f : 2.1f), alpha = Smooth(h / .3f);
            var goal = holes[0].at;
            var at = Vector2.Lerp(goal + new Vector2(170, 150) * K, goal, Smooth(h / .7f));
            bool press;
            if (Drags && holes.Count > 1)
            {
                press = h > .8f && h < 2.7f;
                float m = Smooth((h - 1) / 1.35f);
                at = Vector2.Lerp(at, holes[1].at, m) - new Vector2(0, Mathf.Sin(m * Mathf.PI) * 46 * K);
                alpha *= 1 - Smooth((h - 2.9f) / .4f);
            }
            else
            {
                press = h > .85f && h < 1.25f;
                alpha *= 1 - Smooth((h - 1.6f) / .4f);
            }
            if (alpha <= 0) return;
            // Low on the screen it reaches in from the side, or it would hang out below.
            float turn = goal.y > contentRect.height * .78f ? -1.35f : -.32f, size = K * (press ? .91f : 1), c = Mathf.Cos(turn) * size, s = Mathf.Sin(turn) * size;
            Vector2 V(float x, float y) => at + new Vector2(x * c - y * s, x * s + y * c);
            Color Of(Color color, float a = 1)
            {
                color.a = a * alpha;
                return color;
            }
            void Line(params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(V(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i + 1]));
            }
            void Shape(float dx, float dy)
            {
                p.BeginPath();
                for (int i = 0; i < Outline.Count; i++)
                {
                    var to = V(Outline[i].x, Outline[i].y) + new Vector2(dx, dy) * K;
                    if (i == 0) p.MoveTo(to); else p.LineTo(to);
                }
                p.ClosePath();
            }
            if (press) FacePaint.Circle(p, at, 30 * K, 5 * K, Of(GeneralText.Hex(0xffe08a), .9f));
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            foreach (float wide in new[] { 18f, 9f })
            {
                Shape(0, 8);
                p.lineWidth = wide * K;
                p.strokeColor = Of(Color.black, .16f);
                p.Stroke();
            }
            Shape(0, 0);
            p.fillColor = Of(GeneralText.Hex(0xf4ecdc));
            p.Fill();
            p.lineWidth = 5 * K;
            p.strokeColor = Of(Ink);
            p.Stroke();
            p.lineWidth = 3.5f * K;
            p.strokeColor = Of(Ink, .55f);
            foreach (var (x, y, z) in new[] { (13f, 62f, 92f), (37f, 70f, 94f), (60f, 78f, 98f) })
            {
                Line(x, y, x, z);
                p.Stroke();
            }
            // The sleeve.
            Line(-2, 150, 66, 150, 66, 180, -2, 180);
            p.ClosePath();
            p.fillColor = Of(GeneralText.Hex(0x56663f));
            p.Fill();
            p.lineWidth = 5 * K;
            p.strokeColor = Of(Ink);
            p.Stroke();
            p.lineCap = LineCap.Butt;
        }

        void Confetti(Painter2D p, Vector2 from)
        {
            for (int i = 0; i < 70; i++)
            {
                float t = Time - .5f - i % 7 * .05f;
                if (t < 0 || t > 2.6f) continue;
                float turn = i * 2.399f, v = 240 + i * 53 % 230, spin = i + t * 5;
                var at = from + new Vector2(Mathf.Cos(turn) * v * t * (1 - t * .16f), -60 + Mathf.Sin(turn) * v * t * .8f + 150 * t * t - 120 * t) * K;
                Vector2 x = new Vector2(Mathf.Cos(spin), Mathf.Sin(spin)) * 7 * K, y = new Vector2(-Mathf.Sin(spin), Mathf.Cos(spin)) * 4 * K;
                var color = Paper[i % 4];
                color.a = 1 - Smooth((t - 1.7f) / .9f);
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(at - x - y);
                p.LineTo(at + x - y);
                p.LineTo(at + x + y);
                p.LineTo(at - x + y);
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
