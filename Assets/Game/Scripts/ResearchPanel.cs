using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>
    /// The research tree over the whole screen: the flag in the middle, a branch of four steps to every corner before its own picture,
    /// and beside it what the chosen step changes. Laid out in the points of the drawing it was made from: 1600 by 900 lying, 900 by 1600 or more standing.
    /// </summary>
    public class ResearchPanel
    {
        class Node
        {
            public Tech tech;
            public VisualElement root;
            public Label name, value, hours;
            public Vector2 at;
            /// <summary>When it was finished, for the flash.</summary>
            public float flash = -9;
        }

        const float SlideSeconds = .28f, NextAfter = 1.5f, HeadHigh = 84, ShowWide = 480, Small = 112, Large = 132;
        /// <summary>Of the four steps from the middle, for the lower right corner.</summary>
        static readonly Vector2[] Lying = { new(172, 92), new(262, 262), new(372, 100), new(470, 270) }, Standing = { new(122, 118), new(322, 150), new(150, 330), new(322, 420) };
        /// <summary>The corner of each branch.</summary>
        static readonly Vector2[] Corners = { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) };
        static readonly Color Dark = GeneralText.Hex(0x0a0f11), Lit = GeneralText.Hex(0xffcb52);

        readonly VisualElement root, box, sheet, ground, wires, show, words, head;
        readonly Button button, close;
        readonly ResearchPen headPen, showPen, wirePen;
        readonly Node[] nodes = new Node[Balance.Techs.Length];
        readonly GameSession session;
        readonly GameAudio sound;
        readonly GameArt art;
        Tech chosen;
        bool tall;
        Vector2 size, laidOut;
        Vector4 inset;
        float openedAt = -9, wrongAt = -9, nextAt = float.MaxValue;
        int country = -1;

        public bool IsOpen { get; private set; }

        World World => session.World;
        int Me => session.Player;

        public ResearchPanel(VisualElement root, GameSession session, GameArt art, GameAudio sound)
        {
            (this.root, this.session, this.art, this.sound) = (root, session, art, sound);
            box = UiParts.Box(null, "research");
            box.name = "research";
            box.pickingMode = PickingMode.Position;
            root.Insert(root.IndexOf(root.Q("menu")), box);
            sheet = UiParts.Box(box, "research-sheet");
            ground = UiParts.Box(sheet, "research-fill");
            Pen(ground, DrawGround);
            wires = UiParts.Box(sheet, "research-fill");
            wirePen = Pen(wires, DrawWires);
            foreach (var t in Balance.Techs)
            {
                var node = nodes[(int)t] = new Node { tech = t, root = UiParts.Box(sheet, "research-card") };
                node.root.name = "tech" + (int)t;
                node.root.pickingMode = PickingMode.Position;
                node.name = ResearchPen.Word(node.root, ResearchText.Name(t), 0, 0, 19, ResearchPen.Plain);
                node.value = ResearchPen.Word(node.root, ResearchText.Value(t), 0, 0, 19, ResearchPen.Gold);
                node.hours = ResearchPen.Word(node.root, "", 0, 0, 17, GeneralText.Hex(0x2a1d05));
                Pen(node.root, pen => DrawNode(pen, node));
                node.root.RegisterCallback<ClickEvent>(_ => Choose(node.tech, true));
            }
            show = UiParts.Box(sheet, "research-show");
            words = UiParts.Box(show, "research-fill");
            showPen = Pen(words, DrawShow);
            button = Push(show, "researchStart", "city-action", Begin);
            head = UiParts.Box(sheet, "research-fill");
            headPen = Pen(head, DrawHead);
            close = Push(sheet, "researchClose", "city-button", Close);
            UiParts.Cross(close);
            UiParts.Show(box, false);
        }

        ResearchPen Pen(VisualElement e, Action<ResearchPen> draw)
        {
            var pen = new ResearchPen(art, e);
            e.generateVisualContent += c =>
            {
                pen.Paint(c);
                draw(pen);
            };
            return pen;
        }

        static Button Push(VisualElement parent, string name, string style, Action act)
        {
            var b = new Button(act) { name = name };
            b.AddToClassList(style);
            parent.Add(b);
            return b;
        }

        // ---- Open and shut ----

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            openedAt = Time.unscaledTime;
            var now = World.ResearchOf(Me);
            Choose(now.Active ? (Tech)now.what : FirstOpen(), false);
            sound.PlayPanel();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            openedAt = Time.unscaledTime;
            sound.PlayPanel();
        }

        /// <summary>Gone at once, without a move.</summary>
        public void Hide()
        {
            IsOpen = false;
            openedAt = -9;
            UiParts.Show(box, false);
        }

        /// <summary>The step chosen last if it can be begun, otherwise the next one of its branch or of any.</summary>
        Tech FirstOpen()
        {
            if (World.IsOpen(Me, chosen)) return chosen;
            int first = (int)Balance.BranchOf(chosen);
            for (int b = 0; b < Balance.BranchCount; b++)
                for (int k = 0; k < Balance.StepCount; k++)
                {
                    var t = Balance.TechOf((Branch)((first + b) % Balance.BranchCount), k);
                    if (World.IsOpen(Me, t)) return t;
                }
            return chosen;
        }

        void Choose(Tech t, bool loud)
        {
            chosen = t;
            nextAt = float.MaxValue;
            if (loud) sound.PlayPanel();
        }

        void Begin()
        {
            if (session.Order(Command.Research(Me, chosen)) == CommandResult.Ok)
            {
                sound.PlayOrder();
                return;
            }
            if (World.Has(Me, chosen)) return;
            wrongAt = Time.unscaledTime;
            sound.PlayError();
        }

        public void Finished(Tech t)
        {
            nodes[(int)t].flash = Time.unscaledTime;
            if (IsOpen && chosen == t && Balance.StepOf(t) < Balance.StepCount - 1) nextAt = Time.unscaledTime + NextAfter;
        }

        public void Tick()
        {
            float now = Time.unscaledTime, k = ResearchPen.Smooth((now - openedAt) / SlideSeconds);
            if (!IsOpen && k >= 1)
            {
                UiParts.Show(box, false);
                return;
            }
            UiParts.Show(box, true);
            if (country != Me)
            {
                country = Me;
                foreach (var c in nodes) c.flash = -9;
            }
            box.style.translate = new Translate(0, Length.Percent(100 * (IsOpen ? 1 - k : k)));
            if (now >= nextAt) Choose(chosen + 1, false);
            Fit();
            if (!(size.x > 0)) return;
            foreach (var c in nodes) Refresh(c);
            Redraw(wires, wirePen, DrawWires);
            Redraw(words, showPen, DrawShow);
            Redraw(head, headPen, DrawHead);
            bool on = Label(out string text);
            if (button.text != text) button.text = text;
            button.EnableInClassList("city-action--on", on);
            float since = now - wrongAt;
            button.style.translate = new Translate(since < .35f ? Mathf.Sin(now * 70) * 7 : 0, 0);
        }

        static void Redraw(VisualElement e, ResearchPen pen, Action<ResearchPen> draw)
        {
            pen.Words();
            draw(pen);
            pen.WordsDone();
            e.MarkDirtyRepaint();
        }


        // ---- Places ----

        /// <summary>How high the sheet with the chosen step is on an upright screen.</summary>
        float ShowHigh => Mathf.Clamp(size.y * .315f, 480, 566);
        Vector2 Tree => tall ? new Vector2(size.x, size.y - HeadHigh - ShowHigh - 20) : new Vector2(size.x - ShowWide - 24, size.y - HeadHigh);
        Vector2 Middle => new(Tree.x / 2, HeadHigh + Tree.y / 2);
        static float Wide(Tech t) => Balance.StepOf(t) == Balance.StepCount - 1 ? Large : Small;

        void Fit()
        {
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (!(w > 0) || !(h > 0)) return;
            var safe = Screen.safeArea;
            float unit = w / Screen.width;
            var edge = new Vector4(safe.xMin, Screen.height - safe.yMax, Screen.width - safe.xMax, safe.yMin) * unit;
            if (laidOut == new Vector2(w, h) && inset == edge) return;
            (laidOut, inset) = (new Vector2(w, h), edge);
            tall = h > w;
            float freeW = w - edge.x - edge.z, freeH = h - edge.y - edge.w;
            float scale = tall ? Mathf.Min(freeW / 900, freeH / 1600) : Mathf.Min(freeW / 1600, freeH / 900);
            size = new Vector2(freeW, freeH) / scale;
            static void Put(VisualElement e, float x, float y, float width, float height) => (e.style.left, e.style.top, e.style.width, e.style.height) = (x, y, width, height);
            sheet.style.scale = new Scale(new Vector3(scale, scale, 1));
            Put(sheet, edge.x, edge.y, size.x, size.y);
            foreach (var e in new[] { ground, wires, head }) Put(e, 0, 0, size.x, size.y);
            Put(close, size.x - 78, 13, 60, 58);
            var tree = Tree;
            var steps = tall ? Standing : Lying;
            var stretch = new Vector2(Mathf.Clamp(tree.x / (tall ? 900 : 1096), .8f, 1.3f), Mathf.Clamp(tree.y / (tall ? 1130 : 816), .8f, 1.3f));
            foreach (var c in nodes)
            {
                float r = Wide(c.tech);
                c.at = Middle + Vector2.Scale(Vector2.Scale(steps[Balance.StepOf(c.tech)], Corners[(int)Balance.BranchOf(c.tech)]), stretch);
                Put(c.root, c.at.x - r / 2, c.at.y - r / 2, r, r);
                ResearchPen.Put(c.name, r / 2, r + 17, 19);
                ResearchPen.Put(c.value, r / 2, r + 39, 19);
                ResearchPen.Put(c.hours, r / 2, 7, 17);
            }
            Rect v = tall ? new Rect(12, size.y - ShowHigh - 12, size.x - 24, ShowHigh) : new Rect(size.x - ShowWide - 12, HeadHigh + 10, ShowWide, size.y - HeadHigh - 22);
            Put(show, v.x, v.y, v.width, v.height);
            Put(words, 0, 0, v.width, v.height);
            var text = Words;
            Put(button, text.x, text.yMax - 74, text.width, 74);
            ground.MarkDirtyRepaint();
        }

        /// <summary>The picture in the sheet beside the tree, and the words with the button.</summary>
        Rect Photo => tall ? new Rect(24, 24, 400, ShowHigh - 48) : new Rect(24, 24, ShowWide - 48, 296 + Mathf.Max(0, size.y - 900) * .6f);
        Rect Words => tall ? new Rect(452, 28, size.x - 24 - 484, ShowHigh - 52) : new Rect(32, Photo.yMax + 16, ShowWide - 64, size.y - HeadHigh - 22 - Photo.yMax - 40);

        // ---- Drawing ----

        static float Pulse => .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.5f);

        float ShareOf(Tech t)
        {
            var now = World.ResearchOf(Me);
            return now.Active && now.what == (int)t ? Mathf.Clamp01((float)((World.Time - now.start) / (now.end - now.start))) : 0;
        }

        bool Busy(Tech t) => World.ResearchOf(Me).Active && World.ResearchOf(Me).what == (int)t;
        int HoursLeft => Mathf.CeilToInt((float)((World.ResearchOf(Me).end - World.Time) / World.Hour));

        /// <summary>A picture over the four corners, dark in the middle, where the lines meet.</summary>
        void DrawGround(ResearchPen pen)
        {
            if (!(size.x > 0)) return;
            pen.Fill(new Rect(-size.x, -size.y, size.x * 3, size.y * 3), 0, Dark);
            var half = Tree / 2;
            var m = Middle;
            for (int b = 0; b < Balance.BranchCount; b++)
            {
                var c = Corners[b];
                pen.Photo(art.Of((Branch)b), new Rect(c.x < 0 ? 0 : half.x, c.y < 0 ? HeadHigh : m.y, half.x, half.y), .42f);
            }
            var none = Dark;
            none.a = 0;
            pen.Hollow(m.x, m.y, half.magnitude * .48f, Dark);
            float high = half.y * .13f, wide = half.x * .07f;
            pen.Quad(new Rect(0, m.y - high, Tree.x, high), none, Dark);
            pen.Quad(new Rect(0, m.y, Tree.x, high), Dark, none);
            pen.Side(new Rect(m.x - wide, HeadHigh, wide, Tree.y), none, Dark);
            pen.Side(new Rect(m.x, HeadHigh, wide, Tree.y), Dark, none);
        }

        void DrawWires(ResearchPen pen)
        {
            var m = Middle;
            foreach (var c in nodes)
            {
                var from = Balance.StepOf(c.tech) > 0 ? nodes[(int)c.tech - 1].at : m;
                bool done = World.Has(Me, c.tech), lit = done || Busy(c.tech) || World.IsOpen(Me, c.tech);
                pen.Line(new Color(.02f, .03f, .04f, .8f), 15, true, from.x, from.y, c.at.x, c.at.y);
                if (done) pen.Line(new Color(1, .73f, .23f, .28f), 21, true, from.x, from.y, c.at.x, c.at.y);
                if (lit) pen.Line(done ? Lit : ResearchText.Color(Balance.BranchOf(c.tech)), done ? 7 : 5, true, from.x, from.y, c.at.x, c.at.y);
                else pen.Dashed(GeneralText.Hex(0x5a6365), 5, new[] { from.x, from.y, c.at.x, c.at.y }, 8);
            }
            for (int b = 0; b < Balance.BranchCount; b++)
            {
                int known = 0;
                for (int k = 0; k < Balance.StepCount; k++) if (World.Has(Me, Balance.TechOf((Branch)b, k))) known++;
                var c = Corners[b];
                pen.Text($"{GameText.Upper(ResearchText.Name((Branch)b))} <size=70%><color=#e9e2c7>{known}/{Balance.StepCount}</color></size>", m.x + c.x * 24, c.y < 0 ? HeadHigh + 34 : HeadHigh + Tree.y - 32, 32, ResearchText.Color((Branch)b), c.x < 0 ? 1 : -1);
            }
            pen.Glow(m.x, m.y, 105, .3f, Lit);
            pen.Ball(m.x, m.y, 61, GeneralText.Hex(0x3c4748), GeneralText.Hex(0x12191b));
            pen.Ring(m.x, m.y, 59, 5, Lit);
            pen.Flag(Me, m.x - 29, m.y - 36, 58);
            pen.Text($"{World.ResearchCount(Me)}/{Balance.Techs.Length}", m.x, m.y + 27, 22, ResearchPen.Plain);
        }

        void Refresh(Node c)
        {
            bool busy = Busy(c.tech), shut = Shut(c.tech);
            c.name.style.color = shut ? GeneralText.Hex(0xd2d3c8) : ResearchPen.Plain;
            c.value.style.color = shut ? GeneralText.Hex(0xc3c2ae) : ResearchPen.Gold;
            UiParts.Show(c.hours, busy);
            if (busy) c.hours.text = HoursLeft + " sa";
            float f = Time.unscaledTime - c.flash, pop = f is >= 0 and < .5f ? 1 + .1f * Mathf.Sin(f / .5f * Mathf.PI) : 1;
            c.root.style.scale = new Scale(new Vector3(pop, pop, 1));
            c.root.MarkDirtyRepaint();
        }

        bool Shut(Tech t) => !World.Has(Me, t) && !World.IsOpen(Me, t);

        void DrawNode(ResearchPen pen, Node c)
        {
            var t = c.tech;
            float r = Wide(t) / 2, f = Time.unscaledTime - c.flash;
            bool done = World.Has(Me, t), busy = Busy(t), shut = Shut(t);
            var branch = ResearchText.Color(Balance.BranchOf(t));
            pen.Disc(r, r + 5, r + 4, new Color(0, 0, 0, .45f));
            if (done) pen.Glow(r, r, r * 1.5f, .3f, Lit);
            else if (!shut && !World.ResearchOf(Me).Active) pen.Glow(r, r, r * (1.35f + .2f * Pulse), .25f + .3f * Pulse, branch);
            pen.Ball(r, r, r, GeneralText.Hex(done ? 0x6b5526 : shut ? 0x1d2426 : 0x3a4a4e), GeneralText.Hex(done ? 0x241c0b : 0x0e1416));
            pen.Alpha = shut ? .35f : 1;
            pen.Picture(ResearchText.Picture(t), r, r, r * 1.48f);
            pen.Alpha = 1;
            if (busy)
            {
                pen.Ring(r, r, r - 1, 9, GeneralText.Hex(0x3b3420));
                pen.Arc(r, r, r - 1, 9, Lit, -90, -90 + 360 * ShareOf(t));
                pen.Fill(new Rect(r - 32, -6, 64, 26), 9, Lit);
            }
            else pen.Ring(r, r, r - 2, 4, done ? Lit : shut ? GeneralText.Hex(0x5a6264) : branch);
            if (t == chosen) pen.Ring(r, r, r + 2.5f, 5, Color.white);
            if (done)
            {
                pen.Disc(2 * r - 14, 14, 16, Lit);
                pen.Tick(2 * r - 14, 14, 18, GeneralText.Hex(0x2a1d05));
            }
            if (f is < 0 or >= 1) return;
            float s = ResearchPen.Smooth(f);
            pen.Ring(r, r, 40 + 150 * s, 8 * (1 - f), new Color(1, .89f, .59f, 1 - f));
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2 * Mathf.PI / 14;
                pen.Star(r + Mathf.Cos(a) * 170 * s, r + Mathf.Sin(a) * 120 * s, 9 * (1 - f), ResearchPen.Gold);
            }
        }

        /// <summary>Whether the button begins something, and what it says.</summary>
        bool Label(out string text)
        {
            var can = World.CanResearch(Me, chosen);
            text = World.Has(Me, chosen) ? "TAMAMLANDI" : Busy(chosen) ? HoursLeft + " SAAT KALDI" : World.Winner >= 0 ? "MAÇ BİTTİ"
                : can == CommandResult.NeedsResearch ? "ÖNCE " + GameText.Upper(ResearchText.Name(chosen - 1)) : can == CommandResult.Busy ? "BAŞKA ARAŞTIRMA SÜRÜYOR"
                : can == CommandResult.Ok ? "ARAŞTIR" : "KAYNAK YETMİYOR";
            return can == CommandResult.Ok;
        }

        void DrawShow(ResearchPen pen)
        {
            var t = chosen;
            var b = Balance.BranchOf(t);
            bool done = World.Has(Me, t);
            var photo = Photo;
            pen.Photo(art.Of(b), photo, .8f);
            var night = Dark;
            night.a = .93f;
            pen.Quad(new Rect(photo.x, photo.y + photo.height * .25f, photo.width, photo.height * .55f), new Color(night.r, night.g, night.b, 0), night);
            pen.Quad(new Rect(photo.x, photo.y + photo.height * .8f, photo.width, photo.height * .2f), night, night);
            pen.Frame(photo, 3, GeneralText.Hex(0x06090a), 3);
            var (now, then, unit) = ResearchText.Compare(t);
            float most = (float)Math.Max(now, then);
            void Row(float y, string name, double value, Color color)
            {
                pen.Text(name, photo.x + 22, y, 19, color, -1);
                pen.Text($"{ResearchText.Number(value)} {unit}", photo.xMax - 22, y, 19, color, 1);
                pen.Bar(new Rect(photo.x + 22, y + 14, photo.width - 44, 18), (float)value / most, color);
            }
            Row(photo.yMax - 109, done ? "ÖNCE" : "ŞİMDİ", now, GeneralText.Hex(0x9aa19d));
            Row(photo.yMax - 54, done ? "ŞİMDİ" : "SONRA", then, Lit);

            var r = Words;
            float x = r.center.x, gap = Mathf.Max(0, r.height - 292) / 3, y0 = r.y + 50;
            string title = ResearchText.Name(t);
            float left = x - (116 + title.Length * 16) / 2f;
            pen.Picture(ResearchText.Picture(t), left + 50, y0, 100);
            pen.Text(title, left + 116, y0 - 14, 31, ResearchPen.Plain, -1);
            pen.Text($"{ResearchText.Name(b)}, {Balance.StepOf(t) + 1}. adım", left + 116, y0 + 18, 19, ResearchText.Color(b), -1);
            float y1 = y0 + 50 + gap;
            pen.Text(ResearchText.Value(t), x, y1 + 27, 52, ResearchPen.Gold);
            pen.Text(ResearchText.What(t), x, y1 + 68, 23, GeneralText.Hex(0xd8d2bf));
            if (done) return;
            var cost = Balance.Of(t);
            float y2 = y1 + 84 + gap + 17;
            string money = GameText.Number(cost.money), steel = GameText.Number(cost.steel), hours = $"{cost.hours:0} sa";
            float at = x - (38 * 3 + 12.5f * (money.Length + steel.Length + hours.Length) + 36) / 2;
            void Price(Icon icon, string number, bool missing)
            {
                pen.Picture(icon, at + 17, y2, 34);
                pen.Text(number, at + 38, y2, 21, missing ? GeneralText.Hex(0xff7a5c) : ResearchPen.Plain, -1);
                at += 38 + 12.5f * number.Length + 18;
            }
            bool busy = Busy(t);
            Price(Icon.Money, money, !busy && World.StockOf(Me, Rules.Resource.Money) + 1e-6 < cost.money);
            Price(Icon.Steel, steel, !busy && World.StockOf(Me, Rules.Resource.Steel) + 1e-6 < cost.steel);
            pen.Clock(at + 17, y2, ResearchPen.Gold, 13);
            pen.Text(hours, at + 38, y2, 21, ResearchPen.Gold, -1);
        }

        void DrawHead(ResearchPen pen)
        {
            pen.Quad(new Rect(-inset.x * 2, 0, size.x + (inset.x + inset.z) * 2, HeadHigh), GeneralText.Hex(0x1d2527), GeneralText.Hex(0x12181a));
            pen.Quad(new Rect(-inset.x * 2, HeadHigh - 2, size.x + (inset.x + inset.z) * 2, 2), Color.black, Color.black);
            pen.Atom(46, 42, 44, Lit);
            pen.Text("Geliştirme", 82, 42, 32, ResearchPen.Plain, -1);
            float x = size.x - (tall ? 100 : ShowWide + 22);
            void Stock(Icon icon, Rules.Resource r)
            {
                string text = GameText.Short(World.StockOf(Me, r));
                pen.Text(text, x, 42, 23, ResearchPen.Plain, 1);
                x -= 13.5f * text.Length + 22;
                pen.Picture(icon, x, 42, 38);
                x -= 34;
            }
            Stock(Icon.Steel, Rules.Resource.Steel);
            Stock(Icon.Money, Rules.Resource.Money);
        }
    }

    /// <summary>Opens the tree from the map. Its ring fills while something is being researched, and it calls when nothing is.</summary>
    public class ResearchButton : VisualElement
    {
        const float K = FacePaint.K, Size = 112 * K;

        readonly GameSession session;
        readonly ResearchPen pen;
        Vector2 at;

        public ResearchButton(VisualElement root, GameSession session, GameArt art, Action open)
        {
            this.session = session;
            name = "researchOpen";
            AddToClassList("research-open");
            pen = new ResearchPen(art, this);
            generateVisualContent += c =>
            {
                pen.Paint(c);
                Draw();
            };
            RegisterCallback<ClickEvent>(_ => open());
            root.Insert(root.IndexOf(root.Q("menu")), this);
            UiParts.Show(this, false);
        }

        /// <param name="cards">What may lie in the lower right; the button makes way for it.</param>
        public void Tick(bool visible, VisualElement[] cards)
        {
            visible &= session.World.Winner < 0 && !session.World.HasFallen(session.Player);
            bool before = style.display == DisplayStyle.Flex;
            UiParts.Show(this, visible);
            if (!visible) return;
            float w = parent.resolvedStyle.width, h = parent.resolvedStyle.height;
            if (!(w > 0)) return;
            var safe = Screen.safeArea;
            float unit = w / Screen.width, right = (Screen.width - safe.xMax) * unit, bottom = safe.yMin * unit;
            bool tall = h > w;
            var goal = new Vector2(w - right - (tall ? 142 : 150) * K, h - bottom - 190 * K);
            foreach (var card in cards)
            {
                if (!card.ClassListContains("card--open")) continue;
                var r = card.layout;
                if (tall) goal.y = Mathf.Min(goal.y, r.yMin - Size - 56 * K); else goal.x = Mathf.Min(goal.x, r.xMin - Size - 34 * K);
            }
            at = before ? Vector2.Lerp(at, goal, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime)) : goal;
            style.left = at.x;
            style.top = at.y;
            pen.Words();
            Draw();
            pen.WordsDone();
            MarkDirtyRepaint();
        }

        void Draw()
        {
            var w = session.World;
            var now = w.ResearchOf(session.Player);
            bool all = w.ResearchCount(session.Player) == Balance.Techs.Length, idle = !now.Active && !all;
            float x = Size / 2, y = Size / 2, pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4);
            if (idle) pen.Glow(x, y, (84 + 8 * pulse) * K, .22f + .16f * pulse);
            pen.Disc(x, y, 54 * K, new Color(.07f, .086f, .094f, .95f));
            pen.Ring(x, y, 49 * K, 9 * K, GeneralText.Hex(0x39423f));
            if (now.Active)
            {
                float share = Mathf.Clamp01((float)((w.Time - now.start) / (now.end - now.start)));
                pen.Arc(x, y, 49 * K, 9 * K, ResearchPen.Gold, -90, -90 + 360 * share);
                pen.Picture(ResearchText.Unit((Tech)now.what), x, y, 72 * K);
                pen.Fill(new Rect(x - 50 * K, y + 60 * K, 100 * K, 32 * K), 6, ResearchPen.Night);
                pen.Text(Mathf.CeilToInt((float)((now.end - w.Time) / World.Hour)) + " sa", x, y + 77 * K, 21 * K, ResearchPen.Warm);
                return;
            }
            pen.Atom(x, y, 62 * K, idle ? ResearchPen.Gold : ResearchPen.Old);
            if (!idle) return;
            pen.Fill(new Rect(x - 68 * K, y + 60 * K, 136 * K, 34 * K), 6, ResearchPen.Night);
            pen.Text("Araştır", x, y + 78 * K, 23 * K, GeneralText.Hex(0xffe9b0));
        }
    }

    /// <summary>A golden band across the screen when a step is finished.</summary>
    public class ResearchBanner : VisualElement
    {
        const float K = FacePaint.K, Seconds = 3.2f;

        readonly ResearchPen pen;
        readonly System.Collections.Generic.Queue<Tech> waiting = new();
        Tech now;
        float since;
        bool shown;

        public ResearchBanner(VisualElement root, GameArt art)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("research-banner");
            pen = new ResearchPen(art, this);
            generateVisualContent += c =>
            {
                pen.Paint(c);
                Draw();
            };
            root.Insert(root.IndexOf(root.Q("menu")), this);
            UiParts.Show(this, false);
        }

        public void Tell(Tech t) => waiting.Enqueue(t);

        /// <param name="may">Whether the place is free.</param>
        public void Tick(bool may)
        {
            if (shown && Time.unscaledTime - since >= Seconds)
            {
                shown = false;
                UiParts.Show(this, false);
            }
            if (!shown)
            {
                if (!may || waiting.Count == 0) return;
                now = waiting.Dequeue();
                since = Time.unscaledTime;
                shown = true;
                UiParts.Show(this, true);
            }
            float t = Time.unscaledTime - since;
            style.opacity = ResearchPen.Smooth(t / .3f) * (1 - ResearchPen.Smooth((t - 2.8f) / .4f));
            pen.Words();
            Draw();
            pen.WordsDone();
            MarkDirtyRepaint();
        }

        void Draw()
        {
            Rect r = contentRect;
            if (!(r.width > 0)) return;
            float x = r.center.x, y = r.center.y, t = Time.unscaledTime - since;
            pen.Band(r, GeneralText.Hex(0x3a2c0e), .96f);
            float left = Mathf.Max(100 * K, x - 220 * K);
            pen.Glow(left, y, 110 * K, .5f);
            pen.Picture(ResearchText.Picture(now), left, y, (150 + 30 * (1 - ResearchPen.Smooth(t / .3f))) * K);
            pen.Text(ResearchText.Name(now), left + 110 * K, y - 25 * K, 44 * K, ResearchPen.Plain, -1);
            pen.Text($"{ResearchText.Value(now)} {ResearchText.What(now)}", left + 110 * K, y + 29 * K, 34 * K, ResearchPen.Gold, -1);
        }
    }
}
