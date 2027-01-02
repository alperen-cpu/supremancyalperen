using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>
    /// The player's own city: its buildings stand on their plots and are chosen by touching them, the troops in a second picture of the same ground.
    /// Laid out in the points of the drawing it was made from: a sheet of 708 by 836 beside the map, 876 by 1036 below it on an upright screen.
    /// </summary>
    public class CityPanel
    {
        const float K = FacePaint.K, SceneWide = 680, SceneHigh = 400, StripButton = 74;

        static readonly Vector2[] Plots = { new(120, 128), new(340, 128), new(560, 128), new(120, 304), new(340, 304), new(560, 304) };
        /// <summary>In the order they stand in the picture.</summary>
        static readonly Unit[] Troops = { Unit.Infantry, Unit.Tank, Unit.Artillery, Unit.AirDefence, Unit.Plane, Unit.Warship };
        static readonly string[] TroopNames = { "Piyade", "Tank", "Uçak", "Topçu", "Hava savunması", "Savaş gemisi" };
        static readonly (string key, float x, float y)[] Houses =
        {
            ("ev2", 30, 34), ("ev1", 108, 22), ("ku1", 184, 30), ("ev1", 290, 24), ("meydan", 372, 34), ("ev2", 500, 24), ("park", 590, 22), ("ev1", 660, 40),
            ("ev2", 232, 214), ("park", 452, 212), ("ev1", 30, 214), ("ev2", 664, 206)
        };
        static readonly float[][] Streets =
        {
            StripBuilder.Smooth(StripBuilder.Subdivide(new float[] { -20, 214, 110, 198, 220, 214, 340, 212, 450, 200, 580, 192, 700, 200 }, 20), 12),
            StripBuilder.Smooth(StripBuilder.Subdivide(new float[] { 232, -10, 233, 70, 221, 150, 228, 220, 238, 310, 232, 410 }, 20), 12),
            StripBuilder.Smooth(StripBuilder.Subdivide(new float[] { 448, -10, 448, 90, 454, 200, 447, 310, 452, 410 }, 20), 12)
        };
        static readonly float[] Shore = StripBuilder.Smooth(StripBuilder.Subdivide(new float[] { 470, 404, 486, 378, 520, 368, 560, 356, 610, 340, 684, 337 }, 14), 5);
        static readonly Color Gold = GeneralText.Hex(0xffd05e), Pale = GeneralText.Hex(0xcfc9b4), Missing = GeneralText.Hex(0xff7a5c), Ink = GeneralText.Hex(0x2a1d05), Lit = GeneralText.Hex(0xffd668), Green = GeneralText.Hex(0xb4dd77), Hurt = GeneralText.Hex(0xff7a5c);

        readonly VisualElement root, box, sheet, face, scene, strip, well, screenBox, top;
        readonly Button buildingTab, troopTab, action, planes, close;
        readonly VisualElement[] plots = new VisualElement[Plots.Length];
        readonly ResearchPen facePen, scenePen, stripPen;
        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        readonly GameAudio sound;
        int province = -1;
        bool showTroops, tall;
        Building building;
        Unit unit;
        Vector4 laidOut;
        float wrongAt = -9;

        World World => session.World;
        int Me => session.Player;
        public bool IsOpen => province >= 0;
        public VisualElement Box => box;

        public CityPanel(VisualElement root, GameSession session, MapData data, GameArt art, GameAudio sound, Action<int> openPlanes, Action shut)
        {
            (this.root, this.session, this.data, this.art, this.sound) = (root, session, data, art, sound);
            screenBox = root.Q("screen");
            top = root.Q(className: "top");
            box = new VisualElement { name = "city" };
            box.AddToClassList("city");
            screenBox.Insert(screenBox.IndexOf(root.Q("card")), box);
            sheet = UiParts.Box(box, "city-sheet");
            UiParts.Box(sheet, "city-back");
            face = UiParts.Box(sheet, "city-face");
            facePen = Pen(face, DrawFace);
            buildingTab = Tab("buildingTab", Icon.Hammer, "ŞEHİR", false);
            troopTab = Tab("unitTab", Icon.Manpower, "ORDU", true);
            scene = UiParts.Box(sheet, "city-scene");
            scenePen = Pen(scene, DrawScene);
            for (int i = 0; i < plots.Length; i++)
            {
                int n = i;
                plots[i] = UiParts.Box(scene, "city-plot");
                plots[i].name = "plot" + i;
                plots[i].pickingMode = PickingMode.Position;
                plots[i].RegisterCallback<ClickEvent>(_ => Touch(n));
            }
            well = UiParts.Box(sheet, "city-well");
            strip = UiParts.Box(sheet, "city-face");
            stripPen = Pen(strip, DrawStrip);
            action = Push("cityAction", "city-action", Act);
            planes = Push("airButton", "city-button", () => openPlanes(province));
            UiParts.Picture(planes, art.Of(Icon.Plane), "city-button-icon");
            close = Push("cityClose", "city-button", shut);
            UiParts.Cross(close);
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

        static void Redraw(VisualElement e, ResearchPen pen, Action<ResearchPen> draw)
        {
            pen.Words();
            draw(pen);
            pen.WordsDone();
            e.MarkDirtyRepaint();
        }

        Button Push(string name, string style, Action act)
        {
            var b = new Button(act) { name = name };
            b.AddToClassList(style);
            sheet.Add(b);
            return b;
        }

        Button Tab(string name, Icon icon, string text, bool troops)
        {
            var tab = Push(name, "city-tab", () =>
            {
                if (showTroops != troops) sound.PlayPanel();
                showTroops = troops;
                Refresh();
            });
            UiParts.Picture(tab, art.Of(icon), "city-tab-icon");
            UiParts.Text(tab, text, "city-tab-text");
            return tab;
        }

        // ---- What the rest asks ----

        public void Select(int index)
        {
            bool opens = province < 0 && index >= 0;
            province = index;
            box.EnableInClassList("card--open", index >= 0);
            if (index < 0) return;
            if (opens) showTroops = false;
            if (!World.HasHarbour(index))
            {
                if (building == Building.Shipyard) building = Building.Industry;
                if (unit == Unit.Warship) unit = Unit.Infantry;
            }
            Refresh();
        }

        /// <summary>Shows this building of the open city.</summary>
        public void Choose(Building b)
        {
            (building, showTroops) = (b, false);
            Refresh();
        }

        public bool CanBuild(Building b) => province >= 0 && World.Try(Command.Build(Me, province, b)) == CommandResult.Ok;

        /// <summary>What to touch next to have this built: its plot first, then the button.</summary>
        public Rect Next(Building b) => showTroops ? buildingTab.worldBound : building == b ? action.worldBound : plots[(int)b].worldBound;

        // ---- Orders ----

        void Touch(int plot)
        {
            if (province < 0 || !Open(plot)) return;
            if (showTroops) unit = Troops[plot]; else building = (Building)plot;
            sound.PlayPanel();
            Refresh();
        }

        /// <summary>Ships and their yard belong to the coast.</summary>
        bool Open(int plot) => plot != (int)Building.Shipyard || World.HasHarbour(province);

        void Act()
        {
            if (province < 0) return;
            if (showTroops && World.LevelOf(province, Balance.TrainedIn(unit)) == 0)
            {
                building = Balance.TrainedIn(unit);
                showTroops = false;
                sound.PlayPanel();
                Refresh();
                return;
            }
            var answer = session.Order(showTroops ? Command.Train(Me, province, unit) : Command.Build(Me, province, building));
            if (answer != CommandResult.Ok)
            {
                wrongAt = Time.unscaledTime;
                sound.PlayError();
            }
            else if (showTroops) sound.PlayOrder();
            else sound.PlayBuilding();
            Refresh();
        }

        // ---- Places ----

        static void Put(VisualElement e, float x, float y, float width, float height) => (e.style.left, e.style.top, e.style.width, e.style.height) = (x, y, width, height);

        float Wide => tall ? 876 : 708;
        float High => tall ? 1036 : 836;
        float SceneScale => (Wide - 28) / SceneWide;
        float StripTop => 160 + SceneHigh * SceneScale + 14;
        float StripTall => High - StripTop - 20;
        float WellWide => tall ? 300 : 226;
        float StripWide => Wide - 40 - WellWide - 20;

        /// <summary>Called for every picture; the button shakes when an order was refused.</summary>
        public void Tick()
        {
            // Also while shut, so that it waits outside the picture.
            Fit();
            if (province < 0) return;
            float since = Time.unscaledTime - wrongAt;
            action.style.translate = new Translate(since < .35f ? Mathf.Sin(Time.unscaledTime * 70) * 7 : 0, 0);
        }

        void Fit()
        {
            float w = screenBox.layout.width, h = screenBox.layout.height, from = top.layout.yMax;
            var pad = screenBox.resolvedStyle;
            if (!(w > 0) || !(from > 0)) return;
            float left = pad.paddingLeft, right = w - pad.paddingRight, bottom = h - pad.paddingBottom;
            var now = new Vector4(right - left, bottom - from, right, bottom);
            if (now == laidOut) return;
            laidOut = now;
            tall = h > w;
            // On nearly square screens some of the map has to stay in view.
            float scale = tall ? Mathf.Min(K, (right - left - 24) / Wide, (bottom - from) * .68f / High) : Mathf.Min(K, (bottom - from - 12) / High);
            float width = Wide * scale, height = High * scale;
            Put(box, tall ? left + (right - left - width) / 2 : right - width - 10, tall ? bottom - height - 12 : from + 6, width, height);
            Put(sheet, 0, 0, Wide, High);
            sheet.style.scale = new Scale(new Vector3(scale, scale, 1));
            float tab = (Wide - 36) / 2;
            Put(buildingTab, 14, 88, tab, 62);
            Put(troopTab, 22 + tab, 88, tab, 62);
            Put(scene, 14, 160, SceneWide, SceneHigh);
            scene.style.scale = new Scale(new Vector3(SceneScale, SceneScale, 1));
            for (int i = 0; i < plots.Length; i++) Put(plots[i], Plots[i].x - 105, Plots[i].y - 88, 210, 170);
            Put(well, 20, StripTop, WellWide, StripTall);
            Put(strip, 20, StripTop, Wide - 40, StripTall);
            Put(action, 20 + WellWide + 20, StripTop + StripTall - StripButton, StripWide, StripButton);
            Put(close, Wide - 76, 18, 58, 56);
            Put(planes, Wide - 142, 18, 58, 56);
        }

        // ---- Pictures ----

        public void Refresh()
        {
            if (province < 0) return;
            Fit();
            if (!(laidOut.x > 0)) return;
            buildingTab.EnableInClassList("city-tab--on", !showTroops);
            troopTab.EnableInClassList("city-tab--on", showTroops);
            UiParts.Show(planes, World.UnitsOf(province, Unit.Plane) > 0);
            for (int i = 0; i < plots.Length; i++) UiParts.Show(plots[i], Open(i));
            bool on = Label(out string text), jump = showTroops && World.LevelOf(province, Balance.TrainedIn(unit)) == 0;
            action.EnableInClassList("city-action--on", on);
            action.text = on && !jump && CostNow() is { } cost ? $"{text}  <size=78%>{ResearchText.Short(cost.hours)}</size>" : text;
            Redraw(face, facePen, DrawFace);
            Redraw(scene, scenePen, DrawScene);
            Redraw(strip, stripPen, DrawStrip);
        }

        void DrawFace(ResearchPen pen)
        {
            if (province < 0) return;
            var p = data.provinces[province];
            int owner = World.OwnerOf(province);
            pen.Flag(owner, 22, 21, 66);
            float edge = Wide - (World.UnitsOf(province, Unit.Plane) > 0 ? 156 : 92);
            for (int r = Balance.ResourceCount - 1; r >= 0; r--)
            {
                double amount = World.YieldOf(province, (Rules.Resource)r);
                if (amount <= 0) continue;
                string text = "+" + GameText.Number(amount);
                bool hurt = World.BlockaderOf(province) >= 0 || World.DamageOf(province) > 0 && World.SpecialtyOf(province) == (Rules.Resource)r;
                pen.Text(text, edge, 46, 21, hurt ? Hurt : Green, 1);
                edge -= 12.5f * text.Length + 20;
                pen.Picture(art.Of((Rules.Resource)r), edge, 46, 34);
                edge -= 24;
            }
            pen.Text(p.name, 102, 34, Mathf.Min(31, (edge - 108) / (p.name.Length * .56f)), ResearchPen.Plain, -1);
            string people = World.InRevolt(province) ? $"İsyan var, {World.RebelsOf(province)} isyancı" : World.InciterOf(province) >= 0 && World.RevoltLeft(province) >= 0 ? $"{data.countries[World.InciterOf(province)].name} kışkırtıyor, {Balance.CalmGarrison} asker gönder" : World.UnrestOf(province) < Balance.Restless / 2 ? "" : World.RevoltLeft(province) >= 0 ? $"Huzursuz, {Balance.CalmGarrison} asker gönder" : "Halk sakinleşiyor";
            if (people.Length > 0)
            {
                pen.Whole(art.City("isyan-yuz"), 112, 61, .115f);
                pen.Text(people, 130, 62, 18, World.InRevolt(province) || World.RevoltLeft(province) >= 0 ? Hurt : Green, -1);
                return;
            }
            if (!World.IsOccupied(province))
            {
                pen.Text(data.countries[owner].name, 102, 62, 18, GeneralText.Hex(0xa9ab9d), -1);
                return;
            }
            pen.Flag(World.CoreOf(province), 102, 52, 28);
            pen.Bar(new Rect(138, 56, 170, 13), (float)World.IntegrationOf(province), GeneralText.Hex(0xc4462c));
        }

        void DrawGround(ResearchPen pen)
        {
            var dim = new Color(.8f, .8f, .8f);
            pen.Quad(new Rect(0, 0, SceneWide, SceneHigh), dim, dim, art.Ground);
            foreach (var s in Streets) pen.Line(GeneralText.Hex(0x1d2220), 22, false, s);
            foreach (var s in Streets) pen.Line(GeneralText.Hex(0x565a52), 17, false, s);
            pen.Dashed(GeneralText.Hex(0xcfc79a), 1.6f, Streets[0], 11);
        }

        void DrawScene(ResearchPen pen)
        {
            if (province < 0) return;
            DrawGround(pen);
            if (showTroops) DrawTroops(pen); else DrawBuildings(pen);
            pen.Frame(new Rect(1, 1, SceneWide - 2, SceneHigh - 2), 8, GeneralText.Hex(0x0a0d0e), 3);
        }

        void DrawBuildings(ResearchPen pen)
        {
            bool coast = World.HasHarbour(province);
            if (coast)
            {
                pen.Shape(GeneralText.Hex(0x1f4a63), Shore, new Vector2(SceneWide, SceneHigh));
                pen.Line(new Color(.62f, .73f, .69f, .6f), 2.5f, false, Shore);
            }
            var shade = new Color(.72f, .72f, .72f);
            foreach (var (key, x, y) in Houses) pen.Stand(art.City(key), x, y, .27f, shade);
            if (!coast) pen.Stand(art.City("park"), Plots[5].x, Plots[5].y, .5f, shade);
            var work = World.ConstructionOf(province);
            for (int i = 0; i < Plots.Length; i++)
            {
                if (!Open(i)) continue;
                var b = (Building)i;
                float x = Plots[i].x, y = Plots[i].y + 6;
                int level = World.LevelOf(province, b);
                bool busy = work.Active && work.what == i;
                if (b == building) Chosen(pen, x, y);
                if (busy)
                {
                    if (level > 0) pen.Stand(art.City(Cities.NameOf(b, level)), x - 26, y, .34f, Color.white);
                    pen.Stand(art.City("insaat"), x + (level > 0 ? 44 : 0), y + 4, .42f, Color.white);
                }
                else if (level > 0) pen.Stand(art.City(Cities.NameOf(b, level)), x, y, level == 3 ? .42f : .48f, Color.white);
                else
                {
                    pen.Oval(x, y, 88, 46, 0, new Color(.04f, .06f, .055f, .33f));
                    pen.Oval(x, y, 88, 46, 3, new Color(.91f, .89f, .78f, .6f), true);
                    pen.Stand(art.City(Cities.NameOf(b, 1)), x, y, .46f, new Color(1, 1, 1, .3f));
                    pen.Disc(x, y - 4, 22, new Color(0, 0, 0, .5f));
                    pen.Disc(x, y - 6, 21, GeneralText.Hex(0xe9b545));
                    pen.Line(Ink, 5, false, x - 11, y - 6, x + 11, y - 6);
                    pen.Line(Ink, 5, false, x, y - 17, x, y + 5);
                }
                pen.Text(GameText.Of(b), x, y + 47, 17, ResearchPen.Plain);
                if (busy) Progress(pen, x, y + 61, work);
                else if (level > 0)
                    for (int k = 0; k < Balance.MaxLevel; k++)
                    {
                        pen.Fill(new Rect(x - 35 + k * 24, y + 60, 22, 9), 2, new Color(0, 0, 0, .75f));
                        pen.Fill(new Rect(x - 34 + k * 24, y + 61, 20, 7), 2, k < level ? GeneralText.Hex(0xffcb52) : GeneralText.Hex(0x101514));
                    }
            }
        }

        static void Chosen(ResearchPen pen, float x, float y)
        {
            pen.Oval(x, y, 103, 56, 0, new Color(1, .79f, .28f, .16f));
            pen.Oval(x, y, 107, 60, 8, new Color(1, .79f, .28f, .25f));
            pen.Oval(x, y, 103, 56, 3.5f, Lit);
        }

        void Progress(ResearchPen pen, float x, float y, Order order) =>
            pen.Bar(new Rect(x - 60, y, 120, 14), (float)((World.Time - order.start) / (order.end - order.start)), GeneralText.Hex(0xefbd55));

        void DrawTroops(ResearchPen pen)
        {
            pen.Fill(new Rect(0, 0, SceneWide, SceneHigh), 0, new Color(.04f, .06f, .05f, .2f));
            var work = World.TrainingOf(province);
            for (int i = 0; i < Plots.Length; i++)
            {
                if (!Open(i)) continue;
                var u = Troops[i];
                float x = Plots[i].x, y = i < 3 ? 112 : 296;
                bool ready = World.LevelOf(province, Balance.TrainedIn(u)) > 0;
                if (u == unit) Chosen(pen, x, y + 9);
                if (!ready)
                {
                    pen.Oval(x, y - 3, 88, 46, 0, new Color(.04f, .06f, .055f, .33f));
                    pen.Oval(x, y - 3, 88, 46, 3, new Color(.91f, .89f, .78f, .6f), true);
                    pen.Alpha = .3f;
                }
                pen.Picture(art.Of(u), x, y - (ready ? 21 : 17), ready ? 156 : 140);
                pen.Alpha = 1;
                if (!ready) pen.Lock(x, y - 10, 42, GeneralText.Hex(0xe9e2c7));
                int count = World.UnitsOf(province, u);
                if (count > 0)
                {
                    string text = count.ToString();
                    float wide = Mathf.Max(38, 20 + 12.5f * text.Length);
                    var plate = new Rect(x + 97 - wide, y - 81, wide, 34);
                    pen.Fill(plate, 7, GeneralText.Hex(0x2f5b2c));
                    pen.Frame(plate, 7, GeneralText.Hex(0xb7dc7c), 2);
                    pen.Text(text, plate.center.x, plate.center.y + 1, 21, Color.white);
                }
                pen.Text(TroopNames[(int)u], x, y + (ready ? 59 : 50), 17, ResearchPen.Plain);
                if (work.Active && work.what == (int)u) Progress(pen, x, y + 73, work);
                else if (!ready) pen.Text(GameText.Of(Balance.TrainedIn(u)) + " gerek", x, y + 71, 15, GeneralText.Hex(0xffb38a));
            }
        }

        // ---- The strip below ----

        static string Percent(double share) => "%" + Mathf.RoundToInt((float)share * 100);

        /// <summary>What the next level brings.</summary>
        (string gain, string what) Effect(Building b, int level)
        {
            if (level >= Balance.MaxLevel) return ("En üst düzey", "geliştirilecek bir şey kalmadı");
            string faster = Percent(Balance.TrainingBonus) + " daha hızlı";
            switch (b)
            {
                case Building.Industry:
                    double now = World.YieldOf(province, Rules.Resource.Money), oil = World.IsOil(province) ? Balance.OilMoney * (World.BlockaderOf(province) >= 0 ? Balance.BlockadeYield : 1) : 0;
                    double next = oil + (now - oil) * (1 + Balance.IndustryBonus * (level + 1)) / (1 + Balance.IndustryBonus * level);
                    return ($"{GameText.Number(now)} → {GameText.Number(next)}", World.ArmiesAreLimited ? $"para, her saat · ordu sınırı +{Balance.ArmyPerIndustry:0}" : "para, her saat");
                case Building.Barracks: return level > 0 ? (faster, "asker yetişir") : ("Piyade", "ve hava savunması yetişir");
                case Building.Factory: return level > 0 ? (faster, "tank ve topçu yetişir") : ("Tank", "ve topçu yetişir");
                case Building.Airbase: return level > 0 ? (faster, "uçak yetişir") : ("Uçak", "yetişir ve buradan kalkar");
                case Building.Fort: return ($"{Percent(Balance.FortCover * level)} → {Percent(Balance.FortCover * (level + 1))}", "daha az hasar alırsın");
                default: return level > 0 ? (faster, "gemi yetişir") : ("Savaş gemisi", "yetişir");
            }
        }

        Cost? CostNow()
        {
            if (showTroops)
            {
                int ready = World.LevelOf(province, Balance.TrainedIn(unit));
                return World.CostOf(Me, unit, Mathf.Max(1, ready));
            }
            int level = World.LevelOf(province, building);
            return level >= Balance.MaxLevel ? (Cost?)null : World.CostOf(Me, building, level + 1);
        }

        /// <summary>Whether the button leads anywhere, and what it says.</summary>
        bool Label(out string text)
        {
            var can = World.Try(showTroops ? Command.Train(Me, province, unit) : Command.Build(Me, province, building));
            if (showTroops && World.LevelOf(province, Balance.TrainedIn(unit)) == 0)
            {
                text = $"ÖNCE {GameText.Upper(GameText.Of(Balance.TrainedIn(unit)))} KUR";
                return true;
            }
            var work = World.ConstructionOf(province);
            text = can == CommandResult.Ok ? showTroops ? "EĞİT" : World.LevelOf(province, building) > 0 ? "YÜKSELT" : "İNŞA ET"
                : can == CommandResult.MaxLevel ? "TAMAMLANDI"
                : can == CommandResult.Busy ? showTroops ? "EĞİTİM SÜRÜYOR" : work.what == (int)building ? "İNŞAAT SÜRÜYOR" : "BAŞKA İNŞAAT SÜRÜYOR"
                : can == CommandResult.ArmyFull ? "ORDU SINIRI DOLU"
                : can == CommandResult.TooExpensive ? "KAYNAK YETMİYOR" : World.Winner >= 0 ? "MAÇ BİTTİ" : "ŞU AN OLMAZ";
            return can == CommandResult.Ok;
        }

        /// <summary>Damage a unit does in a round, for the bar.</summary>
        static float HitOf(Unit u) => (float)(u == Unit.Artillery ? Balance.Shell(Unit.Infantry) : u == Unit.AirDefence ? Balance.FlakFire : u == Unit.Warship ? Balance.ShipToShip : Balance.Fire(u, Unit.Infantry, true));

        void DrawStrip(ResearchPen pen)
        {
            if (province < 0) return;
            float x = WellWide + 20, w = StripWide, h = StripTall, middle = WellWide / 2;
            var cost = CostNow();
            if (showTroops)
            {
                pen.Picture(art.Of(unit), middle, h / 2, WellWide - 46);
                pen.Text(TroopNames[(int)unit], x, 18, 29, ResearchPen.Plain, -1);
                bool land = World.ArmiesAreLimited && unit != Unit.Plane && unit != Unit.Warship;
                string here = World.UnitsOf(province, unit).ToString();
                pen.Text(here, x + w, 18, 25, Gold, 1);
                pen.Text("Burada", x + w - here.Length * 14.5f - 8, 19, 19, Pale, 1);
                if (land)
                {
                    int size = World.ArmySizeOf(Me), limit = World.ArmyLimitOf(Me);
                    pen.Text($"Ordu {size}/{limit}", x + w - here.Length * 14.5f - 100, 19, 19, size >= limit ? Missing : Pale, 1);
                }
                float wide = (w - 28) / 3;
                void Power(int i, string name, float share)
                {
                    pen.Text(name, x + i * (wide + 14), 56, 17, Pale, -1);
                    pen.Bar(new Rect(x + i * (wide + 14), 70, wide, 11), Mathf.Min(1, share), GeneralText.Hex(0xefbd55));
                }
                Power(0, "Can", (float)Balance.HitPoints(unit) / 60);
                Power(1, "Vuruş", HitOf(unit) / 12);
                Power(2, "Hız", (float)Balance.Speed(unit) / 120);
            }
            else
            {
                int level = World.LevelOf(province, building);
                var sprite = art.City(Cities.NameOf(building, Mathf.Min(Balance.MaxLevel, level + 1)));
                float fit = Mathf.Min((WellWide - 34) / sprite.rect.width, (h - 44) / sprite.rect.height);
                pen.Whole(sprite, middle, h / 2 + (cost.HasValue ? 8 : 0), fit);
                if (cost.HasValue) pen.Text($"Düzey {level + 1}", 18, 25, 19, Gold, -1);
                pen.Text(GameText.Of(building), x, 18, 29, ResearchPen.Plain, -1);
                var (gain, what) = Effect(building, level);
                pen.Text(gain, x, 54, 27, Gold, -1);
                pen.Text(what, x, 82, 19, Pale, -1);
            }
            if (cost is { } c)
            {
                float at = x, y = (94 + h - StripButton) / 2;
                for (int r = 0; r < Balance.ResourceCount; r++)
                {
                    double amount = c.Of((Rules.Resource)r);
                    if (amount <= 0) continue;
                    string number = GameText.Number(amount);
                    pen.Picture(art.Of((Rules.Resource)r), at + 17, y, 34);
                    pen.Text(number, at + 38, y, 21, World.StockOf(Me, (Rules.Resource)r) + 1e-6 < amount ? Missing : ResearchPen.Plain, -1);
                    at += 38 + 12 * number.Length + 16;
                }
            }
        }
    }
}
