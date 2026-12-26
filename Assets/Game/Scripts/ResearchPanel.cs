using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>
    /// The research tree over the whole screen: four branches of four cards and a place that shows what the chosen one does.
    /// Laid out in the points of the drawing it was made from: 1600 by 900 lying, 900 by 1600 standing.
    /// </summary>
    public class ResearchPanel
    {
        class Card
        {
            public Tech tech;
            public VisualElement root;
            public Label name, value, hours;
            public Rect place;
            /// <summary>When it was finished, for the flash.</summary>
            public float flash = -9;
        }

        const float SlideSeconds = .28f, NextAfter = 1.5f, HeadHigh = 92;

        readonly VisualElement root, box, sheet, wires, show, head, button, closeSign;
        readonly ResearchScene scene;
        readonly ResearchPen headPen, showPen;
        readonly Card[] cards = new Card[Balance.Techs.Length];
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
            box.generateVisualContent += DrawBack;
            root.Insert(root.IndexOf(root.Q("menu")), box);
            sheet = UiParts.Box(box, "research-sheet");
            wires = UiParts.Box(sheet, "research-fill");
            var wirePen = new ResearchPen(art, wires);
            wires.generateVisualContent += c =>
            {
                wirePen.Paint(c);
                DrawWires(wirePen);
            };
            foreach (Branch b in Enum.GetValues(typeof(Branch))) ResearchPen.Word(wires, ResearchText.Name(b), 0, 0, 25, ResearchText.Color(b)).name = "branch" + (int)b;
            foreach (var t in Balance.Techs)
            {
                var card = cards[(int)t] = new Card { tech = t, root = UiParts.Box(sheet, "research-card") };
                card.root.name = "tech" + (int)t;
                card.root.pickingMode = PickingMode.Position;
                card.name = ResearchPen.Word(card.root, ResearchText.Name(t), 0, 0, 22, ResearchPen.Plain);
                card.value = ResearchPen.Word(card.root, ResearchText.Value(t), 0, 0, 25, ResearchPen.Gold);
                card.hours = ResearchPen.Word(card.root, "", 44, 23, 19, ResearchPen.Warm);
                var pen = new ResearchPen(art, card.root);
                card.root.generateVisualContent += c =>
                {
                    pen.Paint(c);
                    DrawCard(pen, card);
                };
                card.root.RegisterCallback<ClickEvent>(_ => Choose(card.tech, true));
            }
            show = UiParts.Box(sheet, "research-show");
            showPen = new ResearchPen(art, show);
            show.generateVisualContent += c =>
            {
                showPen.Paint(c);
                DrawShow(showPen);
            };
            show.Add(scene = new ResearchScene(art));
            button = UiParts.Box(show, "research-button");
            button.name = "researchStart";
            button.pickingMode = PickingMode.Position;
            button.RegisterCallback<ClickEvent>(_ => Begin());
            head = UiParts.Box(box, "research-head");
            headPen = new ResearchPen(art, head);
            head.generateVisualContent += c =>
            {
                headPen.Paint(c);
                DrawHead(headPen);
            };
            closeSign = UiParts.Box(head, "research-close");
            closeSign.name = "researchClose";
            closeSign.pickingMode = PickingMode.Position;
            closeSign.RegisterCallback<ClickEvent>(_ => Close());
            UiParts.Show(box, false);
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
            scene.Set(t);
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
            cards[(int)t].flash = Time.unscaledTime;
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
                foreach (var c in cards) c.flash = -9;
            }
            box.style.translate = new Translate(0, Length.Percent(100 * (IsOpen ? 1 - k : k)));
            if (now >= nextAt) Choose(chosen + 1, false);
            Fit();
            if (!(size.x > 0)) return;
            foreach (var c in cards) Refresh(c);
            showPen.Words();
            DrawShow(showPen);
            showPen.WordsDone();
            headPen.Words();
            DrawHead(headPen);
            headPen.WordsDone();
            scene.Tick();
            wires.MarkDirtyRepaint();
            show.MarkDirtyRepaint();
            head.MarkDirtyRepaint();
        }

        // ---- Places ----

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
            void Put(VisualElement e, float x, float y, float width, float height)
            {
                e.style.left = x;
                e.style.top = y;
                e.style.width = width;
                e.style.height = height;
            }
            // The bar on top reaches from edge to edge, the tree stands in the middle of what is left.
            foreach (var e in new[] { sheet, head }) e.style.scale = new Scale(new Vector3(scale, scale, 1));
            Put(head, edge.x, edge.y, size.x, HeadHigh);
            float width = tall ? 900 : 1600, height = tall ? 1600 : 900;
            Put(sheet, edge.x + (size.x - width) / 2 * scale, edge.y + (size.y - height) / 2 * scale, width, height);
            Put(closeSign, size.x - 92, 8, 80, 76);
            foreach (var c in cards)
            {
                int b = (int)Balance.BranchOf(c.tech), k = Balance.StepOf(c.tech);
                var r = c.place = tall ? new Rect(22 + b * 215, 232 + k * 192, 200, 166) : new Rect(196 + k * 218, 106 + b * 196, 194, 174);
                Put(c.root, r.x, r.y, r.width, r.height);
                ResearchPen.Put(c.name, r.width / 2, r.height * .7f, 22);
                ResearchPen.Put(c.value, r.width / 2, r.height * .875f, 25);
            }
            for (int b = 0; b < Balance.BranchCount; b++)
            {
                var m = Emblem(b);
                ResearchPen.Put(wires.Q<Label>("branch" + b), m.x, m.y + (tall ? 42 : 64), tall ? 22 : 25);
            }
            Rect v = tall ? new Rect(22, 1022, 856, 556) : new Rect(1096, 106, 482, 762);
            Put(show, v.x, v.y, v.width, v.height);
            if (tall) Put(scene, 22, 22, 434, 512); else Put(scene, 22, 22, v.width - 44, 330);
            Put(button, ButtonPlace.x, ButtonPlace.y, ButtonPlace.width, ButtonPlace.height);
            wires.style.width = width;
            wires.style.height = height;
            box.MarkDirtyRepaint();
        }

        Vector2 Emblem(int branch) => tall ? new Vector2(122 + branch * 215, 166) : new Vector2(92, 193 + branch * 196);
        Rect ButtonPlace => tall ? new Rect(478, 452, 356, 82) : new Rect(22, 658, 438, 82);

        // ---- Drawing ----

        static float Pulse => .5f + .5f * Mathf.Sin(Time.unscaledTime * 4);

        void DrawBack(MeshGenerationContext context)
        {
            Rect r = box.contentRect;
            if (!(r.width > 0)) return;
            var pen = new ResearchPen(art, box);
            pen.Paint(context);
            pen.Fill(r, 0, GeneralText.Hex(0x0f1315));
            // A soft light behind the tree.
            var middle = new Color(.26f, .31f, .29f, .4f);
            var none = new Color(.06f, .075f, .08f, 0);
            pen.Quad(new Rect(r.x, r.y, r.width, r.height * .45f), none, middle);
            pen.Quad(new Rect(r.x, r.y + r.height * .45f, r.width, r.height * .55f), middle, none);
            var line = new Color(.51f, .59f, .55f, .07f);
            const float cell = 44;
            for (float x = r.xMin + cell; x < r.xMax; x += cell) pen.Quad(new Rect(x, r.yMin, 1.2f, r.height), line, line);
            for (float y = r.yMin + cell; y < r.yMax; y += cell) pen.Quad(new Rect(r.xMin, y, r.width, 1.2f), line, line);
        }

        float ShareOf(Tech t)
        {
            var now = World.ResearchOf(Me);
            return now.Active && now.what == (int)t ? Mathf.Clamp01((float)((World.Time - now.start) / (now.end - now.start))) : 0;
        }

        bool Busy(Tech t) => World.ResearchOf(Me).Active && World.ResearchOf(Me).what == (int)t;
        int HoursLeft => Mathf.CeilToInt((float)((World.ResearchOf(Me).end - World.Time) / World.Hour));

        void DrawWires(ResearchPen pen)
        {
            foreach (var c in cards)
            {
                int b = (int)Balance.BranchOf(c.tech), k = Balance.StepOf(c.tech);
                var m = Emblem(b);
                Rect r = c.place;
                float x1, y1, x2, y2;
                if (tall) (x1, y1, x2, y2) = (r.center.x, k > 0 ? cards[(int)c.tech - 1].place.yMax : m.y + 48, r.center.x, r.yMin);
                else (x1, y1, x2, y2) = (k > 0 ? cards[(int)c.tech - 1].place.xMax : m.x + 58, r.center.y, r.xMin, r.center.y);
                bool lit = World.Has(Me, c.tech) || Busy(c.tech);
                pen.Line(GeneralText.Hex(0x12171a), 12, false, x1, y1, x2, y2);
                pen.Line(GeneralText.Hex(0x3b4444), 6, false, x1, y1, x2, y2);
                if (!lit && !World.IsOpen(Me, c.tech)) continue;
                pen.Alpha = lit ? 1 : .35f;
                pen.Line(ResearchText.Color((Branch)b), 6, false, x1, y1, x2, y2);
                pen.Alpha = 1;
                if (!lit) continue;
                float u = (Time.unscaledTime * 1.1f + k * .3f) % 1;
                pen.Glow(Mathf.Lerp(x1, x2, u), Mathf.Lerp(y1, y2, u), 20, .9f);
            }
            for (int b = 0; b < Balance.BranchCount; b++)
            {
                var m = Emblem(b);
                float y = m.y - (tall ? 0 : 14), radius = tall ? 48 : 56;
                pen.Disc(m.x, y, radius, GeneralText.Hex(0x1c2326));
                pen.Ring(m.x, y, radius, 5, ResearchText.Color((Branch)b));
                pen.Picture(ResearchText.Of((Branch)b), m.x, m.y - (tall ? 6 : 18), tall ? 80 : 92);
                if (tall) pen.Fill(new Rect(m.x - 52, m.y + 26, 104, 30), 5, GeneralText.Hex(0x12171a));
            }
        }

        void Refresh(Card c)
        {
            bool busy = Busy(c.tech), shut = !busy && !World.Has(Me, c.tech) && !World.IsOpen(Me, c.tech);
            c.name.style.color = shut ? GeneralText.Hex(0x7b8380) : ResearchPen.Plain;
            c.value.style.color = shut ? GeneralText.Hex(0x6a716e) : ResearchPen.Gold;
            UiParts.Show(c.hours, busy);
            if (busy) c.hours.text = HoursLeft + " sa";
            float f = Time.unscaledTime - c.flash, pop = f is >= 0 and < .5f ? 1 + .1f * Mathf.Sin(f / .5f * Mathf.PI) : 1;
            c.root.style.scale = new Scale(new Vector3(pop, pop, 1));
            c.root.MarkDirtyRepaint();
        }

        void DrawCard(ResearchPen pen, Card c)
        {
            var t = c.tech;
            float w = c.place.width, h = c.place.height, f = Time.unscaledTime - c.flash;
            bool done = World.Has(Me, t), busy = Busy(t), open = World.IsOpen(Me, t) && !busy, shut = !done && !busy && !open;
            var r = new Rect(0, 0, w, h);
            if (done || busy) pen.Glow(w / 2, h / 2, w * .85f, done ? .1f : .07f + .06f * Pulse);
            if (done) pen.Shade(r, 10, GeneralText.Hex(0x4b4424), GeneralText.Hex(0x26261c));
            else if (shut) pen.Shade(r, 10, GeneralText.Hex(0x1a1f21), GeneralText.Hex(0x14181a));
            else pen.Shade(r, 10, GeneralText.Hex(0x323b3d), GeneralText.Hex(0x20272a));
            if (busy) pen.Waves(r, ShareOf(t), Time.unscaledTime, new Color(.89f, .66f, .18f, .34f));
            pen.Alpha = shut ? .3f : 1;
            pen.Picture(ResearchText.Picture(t), w / 2, h * .33f, h * .62f);
            pen.Alpha = 1;
            var branch = ResearchText.Color(Balance.BranchOf(t));
            bool picked = t == chosen;
            pen.Frame(r, 10, picked ? GeneralText.Hex(0xfff1c4) : done ? ResearchPen.Gold : busy ? GeneralText.Own : open ? branch : GeneralText.Hex(0x353d3e), picked ? 5 : 3);
            if (open && !World.ResearchOf(Me).Active)
            {
                float grow = 6 * Pulse + 2;
                pen.Alpha = .7f * (1 - Pulse);
                pen.Frame(new Rect(-grow, -grow, w + 2 * grow, h + 2 * grow), 14, branch, 3);
                pen.Alpha = 1;
            }
            if (shut) pen.Lock(w - 24, 18, 28, GeneralText.Hex(0x7b8380));
            if (done)
            {
                pen.Disc(w - 20, 20, 15, ResearchPen.Gold);
                pen.Tick(w - 20, 20, 17, GeneralText.Hex(0x2b230c));
            }
            if (busy) pen.Fill(new Rect(8, 8, 72, 28), 5, ResearchPen.Night);
            if (f is < 0 or >= 1) return;
            float s = ResearchPen.Smooth(f);
            pen.Ring(w / 2, h / 2, 40 + 150 * s, 8 * (1 - f), new Color(1, .89f, .59f, 1 - f));
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2 * Mathf.PI / 14;
                pen.Star(w / 2 + Mathf.Cos(a) * 170 * s, h / 2 + Mathf.Sin(a) * 120 * s, 9 * (1 - f), ResearchPen.Gold);
            }
        }

        void DrawShow(ResearchPen pen)
        {
            var t = chosen;
            float w = tall ? 856 : 482, h = tall ? 556 : 762, x = tall ? 656 : w / 2, y = tall ? 58 : 396;
            pen.Fill(new Rect(0, 0, w, h), 12, new Color(.106f, .13f, .137f, .97f));
            pen.Frame(new Rect(0, 0, w, h), 12, GeneralText.Hex(0x4d5856), 3);
            pen.Text(ResearchText.Name(t), x, y, 40, ResearchPen.Plain);
            pen.Text(ResearchText.Value(t), x, y + 66, 62, ResearchPen.Gold);
            pen.Text(ResearchText.What(t), x, y + 116, 27, ResearchPen.Soft);
            bool done = World.Has(Me, t), busy = Busy(t);
            var cost = Balance.Of(t);
            float row = y + (tall ? 200 : 182), gap = tall ? 118 : 138;
            if (done)
            {
                int step = Balance.StepOf(t);
                for (int i = 0; i <= step; i++) pen.Star(x + (i - step / 2f) * 58, row + 16, 25, ResearchPen.Gold);
            }
            else
            {
                void Price(int place, Rules.Resource r, Icon icon, double amount)
                {
                    pen.Picture(icon, x + place * gap, row, 62);
                    bool missing = !busy && World.StockOf(Me, r) + 1e-6 < amount;
                    pen.Text(GameText.Number(amount), x + place * gap, row + 48, 24, missing ? GeneralText.Hex(0xff7a5c) : ResearchPen.Plain);
                }
                Price(-1, Rules.Resource.Money, Icon.Money, cost.money);
                Price(0, Rules.Resource.Steel, Icon.Steel, cost.steel);
                pen.Clock(x + gap, row, ResearchPen.Warm);
                pen.Text($"{cost.hours:0} sa", x + gap, row + 48, 24, ResearchPen.Plain);
            }
            var can = World.CanResearch(Me, t);
            bool ok = can == CommandResult.Ok;
            var b = ButtonPlace;
            float since = Time.unscaledTime - wrongAt;
            if (since < .35f) b.x += Mathf.Sin(Time.unscaledTime * 70) * 7;
            if (ok) pen.Glow(b.center.x, b.center.y, b.width * .56f, .07f + .06f * Pulse);
            pen.Fill(b, 9, done ? GeneralText.Hex(0x3c4a2a) : ok ? GeneralText.Own : GeneralText.Hex(0x262d2f));
            if (busy) pen.Fill(new Rect(b.x, b.y, b.width * ShareOf(t), b.height), 9, new Color(.89f, .66f, .18f, .55f));
            pen.Frame(b, 9, ok ? GeneralText.Hex(0xffe29a) : GeneralText.Hex(0x48524f), 3);
            string text = done ? "HAZIR" : busy ? HoursLeft + " SAAT KALDI" : World.Winner >= 0 ? "MAÇ BİTTİ" : can == CommandResult.NeedsResearch ? "KİLİTLİ"
                : can == CommandResult.Busy ? "ARAŞTIRMA SÜRÜYOR" : ok ? "ARAŞTIR" : "KAYNAK YETMİYOR";
            pen.Text(text, b.center.x, b.center.y + 2, ok ? 36 : 27, ok ? GeneralText.Hex(0x17130a) : done ? GeneralText.Hex(0xd6eaa8) : ResearchPen.Soft);
        }

        void DrawHead(ResearchPen pen)
        {
            float w = size.x;
            pen.Quad(new Rect(0, 0, w, HeadHigh), new Color(.08f, .1f, .106f, .98f), new Color(.08f, .1f, .106f, .98f));
            pen.Quad(new Rect(0, HeadHigh - 2, w, 3), GeneralText.Hex(0x3b4444), GeneralText.Hex(0x3b4444));
            if (!tall)
            {
                pen.Atom(58, 46, 50, ResearchPen.Gold);
                pen.Text("Geliştirme", 104, 48, 40, ResearchPen.Plain, -1);
            }
            float x = tall ? 30 : 470;
            pen.Picture(Icon.Money, x + 26, 46, 54);
            pen.Text(GameText.Short(World.StockOf(Me, Rules.Resource.Money)), x + 62, 48, 28, ResearchPen.Plain, -1);
            pen.Picture(Icon.Steel, x + 212, 46, 54);
            pen.Text(GameText.Short(World.StockOf(Me, Rules.Resource.Steel)), x + 248, 48, 28, ResearchPen.Plain, -1);
            float bx = tall ? 400 : 880, bw = w - (tall ? 510 : 1040), share = World.Endless ? 1 : Mathf.Clamp01((float)(World.Time / Balance.MatchLength));
            pen.Fill(new Rect(bx, 56, bw, 12), 6, GeneralText.Hex(0x0e1213));
            pen.Fill(new Rect(bx, 56, Mathf.Max(12, bw * share), 12), 6, GeneralText.Own);
            pen.Text(session.DayText(World.Time), bx, 34, 25, GeneralText.Hex(0xffe9b0), -1);
            int known = World.ResearchCount(Me);
            for (int i = 0; i < cards.Length; i++) pen.Star(bx + bw - 10 - (cards.Length - 1 - i) * (tall ? 15 : 22), 34, tall ? 7 : 9, i < known ? ResearchPen.Gold : GeneralText.Hex(0x454e4e));
            pen.Fill(new Rect(w - 86, 18, 64, 58), 8, GeneralText.Hex(0x2b3336));
            var sign = GeneralText.Hex(0xd9d3c0);
            pen.Line(sign, 5, true, w - 64, 37, w - 44, 57);
            pen.Line(sign, 5, true, w - 44, 37, w - 64, 57);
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
