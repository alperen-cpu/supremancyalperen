using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The list of the player's cities, those in which something can be built first, and the round button that opens it.</summary>
    public class CitiesPage
    {
        const float RefreshSeconds = .5f, Round = 112 * FacePaint.K;

        class Row
        {
            public int province, building;
            public Label state;
            public Button go;
            public readonly VisualElement[] pictures = new VisualElement[Balance.BuildingCount];
            public readonly Label[] levels = new Label[Balance.BuildingCount];
        }

        readonly VisualElement root, open, box, top;
        readonly Label badge, summary;
        readonly ScrollView list;
        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly Action<int, int> go;
        readonly List<Row> rows = new();
        float nextRefresh;
        Vector2 at;

        World World => session.World;
        int Me => session.Player;
        public bool IsOpen { get; private set; }

        /// <param name="go">Shows a city on the map, with the building that can be built there, or -1.</param>
        public CitiesPage(VisualElement root, GameSession session, MapData data, GameArt art, GameAudio sound, Action<int, int> go)
        {
            (this.root, this.session, this.data, this.art, this.sound, this.go) = (root, session, data, art, sound, go);
            top = root.Q(className: "top");
            open = new Button(Toggle) { name = "citiesOpen" };
            open.AddToClassList("cities-open");
            var ring = UiParts.Box(open, "cities-ring");
            ring.Add(new HouseIcon());
            UiParts.Text(open, "Şehirlerim", "cities-word");
            badge = UiParts.Text(open, "", "cities-badge");
            root.Insert(root.IndexOf(root.Q("menu")), open);

            box = new VisualElement { name = "cities" };
            box.AddToClassList("cities");
            root.Insert(root.IndexOf(root.Q("menu")), box);
            var head = UiParts.Box(box, "cities-head");
            UiParts.Text(head, "Şehirlerim", "cities-title");
            summary = UiParts.Text(head, "", "cities-sum");
            var close = new Button(Toggle) { name = "citiesClose" };
            close.AddToClassList("close");
            box.Add(UiParts.Cross(close));
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden, touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped };
            list.AddToClassList("cities-list");
            box.Add(list);
            UiParts.Show(open, false);
            UiParts.Show(box, false);
        }

        void Toggle()
        {
            if (IsOpen) { Close(); return; }
            IsOpen = true;
            sound.PlayPanel();
            Fill();
            list.scrollOffset = Vector2.zero;
            UiParts.Show(box, true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UiParts.Show(box, false);
        }

        /// <param name="cards">What may lie at the bottom; the button makes way for it on an upright screen.</param>
        public void Tick(bool visible, VisualElement[] cards)
        {
            visible &= World != null && World.Winner < 0 && !World.HasFallen(Me);
            if (!visible) Close();
            bool before = open.style.display == DisplayStyle.Flex;
            UiParts.Show(open, visible);
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (!visible || !(w > 0)) return;
            var safe = Screen.safeArea;
            float unit = w / Screen.width, left = safe.xMin * unit, right = (Screen.width - safe.xMax) * unit, bottom = safe.yMin * unit;
            bool tall = h > w;
            // The buttons of a match with friends lie in the corner.
            var goal = new Vector2(left + (tall ? 14 : 20), h - bottom - 190 * FacePaint.K - (root.ClassListContains("online") ? 116 : 0));
            if (tall)
                foreach (var card in cards)
                    if (card.ClassListContains("card--open")) goal.y = Mathf.Min(goal.y, card.layout.yMin - Round - 56 * FacePaint.K);
            at = before ? Vector2.Lerp(at, goal, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime)) : goal;
            open.style.left = at.x;
            open.style.top = at.y;

            float from = top.worldBound.yMax;
            box.style.left = tall ? left + 12 : w - right - 12 - Mathf.Min(1000, w - left - right - 24);
            box.style.right = right + 12;
            box.style.top = tall ? from + (h - from) * .13f : from + 8;
            box.style.bottom = bottom + 12;

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        /// <summary>The first building that can be built in this city now, or -1.</summary>
        int Next(int province)
        {
            for (int b = 0; b < Balance.BuildingCount; b++)
                if (World.Try(Command.Build(Me, province, (Building)b)) == CommandResult.Ok) return b;
            return -1;
        }

        void Refresh()
        {
            int count = 0, all = 0;
            bool same = true;
            for (int p = 0; p < World.ProvinceCount; p++)
            {
                if (World.OwnerOf(p) != Me) continue;
                all++;
                if (World.MayImprove(Me, p)) count++;
                same &= !IsOpen || rows.Exists(r => r.province == p);
            }
            badge.text = count.ToString();
            UiParts.Show(badge, count > 0);
            if (!IsOpen) return;
            summary.text = $"{all} şehir · " + (count > 0 ? $"{count} tanesinde geliştirme yapılabilir" : "şu an geliştirilecek yer yok");
            // The order stays while it is looked at, unless cities were won or lost.
            if (!same || rows.Count != all) Fill(); else foreach (var row in rows) Show(row);
        }

        int Rank(int province) => World.MayImprove(Me, province) ? 0 : World.ConstructionOf(province).Active ? 1 : Done(province) ? 3 : 2;

        /// <summary>Everything that can stand here is at its highest level.</summary>
        bool Done(int province)
        {
            for (int b = 0; b < Balance.BuildingCount; b++)
                if (World.LevelOf(province, (Building)b) < Balance.MaxLevel && (b != (int)Building.Shipyard || World.HasHarbour(province))) return false;
            return true;
        }

        void Fill()
        {
            list.Clear();
            rows.Clear();
            var own = new List<(int rank, bool capital, string name, int province)>();
            for (int p = 0; p < World.ProvinceCount; p++)
                if (World.OwnerOf(p) == Me) own.Add((Rank(p), World.IsCapital(p), data.provinces[p].name, p));
            own.Sort((x, y) => x.rank != y.rank ? x.rank.CompareTo(y.rank) : x.capital != y.capital ? y.capital.CompareTo(x.capital) : string.Compare(x.name, y.name, StringComparison.CurrentCulture));
            foreach (var city in own) rows.Add(Add(city.province, city.capital, city.name));
            Refresh();
        }

        Row Add(int province, bool capital, string name)
        {
            var row = new Row { province = province };
            var line = new Button(() => Go(row));
            line.AddToClassList("cities-row");
            list.Add(line);
            if (capital) UiParts.Picture(line, art.Of(Icon.Crown), "cities-mark"); else line.Add(new HouseIcon());
            var names = UiParts.Box(line, "cities-names");
            UiParts.Text(names, name, "cities-name");
            row.state = UiParts.Text(names, "", "cities-state");
            for (int b = 0; b < Balance.BuildingCount; b++)
            {
                var cell = UiParts.Box(line, "cities-cell");
                row.pictures[b] = UiParts.Picture(cell, art.Of((Building)b), "cities-picture");
                row.levels[b] = UiParts.Text(cell, "", "cities-level");
                if (b == (int)Building.Shipyard && !World.HasHarbour(province)) cell.style.visibility = Visibility.Hidden;
            }
            row.go = new Button(() => Go(row));
            row.go.AddToClassList("cities-go");
            line.Add(row.go);
            return row;
        }

        void Show(Row row)
        {
            int p = row.province;
            row.building = Next(p);
            bool may = row.building >= 0;
            var work = World.ConstructionOf(p);
            var troops = World.TrainingOf(p);
            row.state.text = work.Active ? $"{GameText.Of((Building)work.what)}: {GameText.Duration(work.end - World.Time)}"
                : may ? World.LevelOf(p, (Building)row.building) == 0 ? $"{GameText.Of((Building)row.building)} kurulabilir" : $"{GameText.Of((Building)row.building)} geliştirilebilir"
                : troops.Active ? $"{GameText.Of((Unit)troops.what)}: {GameText.Duration(troops.end - World.Time)}" : Done(p) ? "Hepsi tamam" : "Kaynak yetmiyor";
            row.state.EnableInClassList("cities-state--busy", work.Active || !may && troops.Active);
            row.state.EnableInClassList("cities-state--may", may);
            for (int b = 0; b < Balance.BuildingCount; b++)
            {
                int level = World.LevelOf(p, (Building)b);
                row.pictures[b].EnableInClassList("cities-picture--none", level == 0);
                row.levels[b].text = level > 0 ? level.ToString() : "";
            }
            row.go.text = may ? "GELİŞTİR" : "Git";
            row.go.EnableInClassList("cities-go--on", may);
        }

        void Go(Row row)
        {
            Close();
            go(row.province, row.building);
        }
    }

    /// <summary>Three small buildings side by side.</summary>
    public class HouseIcon : VisualElement
    {
        public HouseIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("house-icon");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var r = contentRect;
                float u = r.width / 20;
                p.fillColor = resolvedStyle.color;
                void Shape(params float[] xy)
                {
                    p.BeginPath();
                    for (int i = 0; i < xy.Length; i += 2)
                    {
                        var at = new Vector2(r.x + xy[i] * u, r.y + xy[i + 1] * u);
                        if (i == 0) p.MoveTo(at); else p.LineTo(at);
                    }
                    p.ClosePath();
                    p.Fill();
                }
                void Box(float x, float y, float w, float h) => Shape(x, y, x + w, y, x + w, y + h, x, y + h);
                // Two houses with pitched roofs, their doors open, and a tower with windows between them.
                Shape(.2f, 10.6f, 3.9f, 7, 7.6f, 10.6f);
                Shape(1, 10.5f, 6.8f, 10.5f, 6.8f, 19, 4.9f, 19, 4.9f, 14.5f, 2.9f, 14.5f, 2.9f, 19, 1, 19);
                Box(8, 1.5f, 1.4f, 17.5f);
                Box(11, 1.5f, 1.4f, 17.5f);
                for (int i = 0; i < 4; i++) Box(9.3f, 1.5f + i * 5, 1.8f, 2.5f);
                Shape(12.8f, 9.6f, 16.4f, 6, 20, 9.6f);
                Shape(13.6f, 9.5f, 19.2f, 9.5f, 19.2f, 19, 17.4f, 19, 17.4f, 14, 15.4f, 14, 15.4f, 19, 13.6f, 19);
            };
        }
    }
}
