using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Three great works that count towards victory: what they bring, how far they are and where the next one is built. Opened with the round button at the side.</summary>
    public class ProjectsPage
    {
        const float RefreshSeconds = .25f, Round = 112 * FacePaint.K;

        class Card
        {
            public VisualElement box, picture, done, price, bar, fill;
            public Label left, points;
        }

        readonly VisualElement root, box, top, where, open, share;
        readonly Label badge, place, aim;
        readonly Button go;
        readonly Card[] cards = new Card[Balance.ProjectCount];
        readonly GameSession session;
        readonly MapData data;
        readonly GameAudio sound;
        readonly List<int> cities = new();
        readonly Action<int> look;
        int chosen = -1;
        float nextRefresh;
        Vector2 at;

        World World => session.World;
        int Me => session.Player;
        public bool IsOpen { get; private set; }

        /// <param name="look">Shows a city on the map.</param>
        public ProjectsPage(VisualElement root, GameSession session, MapData data, GameArt art, GameAudio sound, Action<int> look)
        {
            (this.root, this.session, this.data, this.sound, this.look) = (root, session, data, sound, look);
            top = root.Q(className: "top");
            var button = new Button(Toggle) { name = "projectsOpen" };
            open = button;
            open.AddToClassList("cities-open");
            var ring = UiParts.Box(open, "cities-ring");
            share = UiParts.Box(ring, "project-share");
            share.generateVisualContent += DrawShare;
            UiParts.Picture(ring, art.City("roket"), "project-rocket");
            UiParts.Text(open, "Projeler", "cities-word");
            badge = UiParts.Text(open, "", "cities-badge");
            root.Insert(root.IndexOf(root.Q("menu")), open);

            box = new VisualElement { name = "projects" };
            box.AddToClassList("cities");
            root.Insert(root.IndexOf(root.Q("menu")), box);
            var head = UiParts.Box(box, "project-head");
            UiParts.Picture(head, art.Of(Icon.Crown), "project-crown");
            var words = UiParts.Box(head, "project-words");
            UiParts.Text(words, "Büyük projeler", "cities-title");
            aim = UiParts.Text(words, "", "project-aim");
            var close = new Button(Toggle) { name = "projectsClose" };
            close.AddToClassList("close");
            box.Add(UiParts.Cross(close));
            for (int i = 0; i < cards.Length; i++)
            {
                var k = (Project)i;
                var c = cards[i] = new Card { box = UiParts.Box(box, "project-card") };
                c.box.pickingMode = PickingMode.Position;
                c.box.RegisterCallback<ClickEvent>(_ =>
                {
                    int site = World.SiteOf(Me, k);
                    if (site < 0) return;
                    Close();
                    look(site);
                });
                c.picture = UiParts.Box(c.box, "project-picture");
                // The finished pad carries its rocket.
                UiParts.Picture(c.picture, art.City(ProjectText.Picture(k, true)), "project-whole");
                if (k == Project.Space) UiParts.Picture(c.picture, art.City("roket"), "project-pad-rocket");
                var side = UiParts.Box(c.box, "project-side");
                var row = UiParts.Box(side, "project-row");
                UiParts.Text(row, (i + 1).ToString(), "project-number");
                UiParts.Text(row, ProjectText.Name(k), "project-name");
                UiParts.Text(side, ProjectText.Gain(k), "project-gain");
                c.points = UiParts.Text(row, $"+{Balance.ProjectPoints}", "project-points");
                c.done = UiParts.Box(side, "project-row");
                c.done.Add(new TickIcon());
                UiParts.Text(c.done, "TAMAM", "project-done");
                c.bar = UiParts.Box(side, "project-bar");
                c.fill = UiParts.Box(c.bar, "project-fill");
                c.left = UiParts.Text(c.bar, "", "project-left");
                c.price = UiParts.Box(side, "project-price");
                var cost = Balance.Of(k);
                row = UiParts.Box(c.price, "project-row");
                foreach (var r in new[] { Rules.Resource.Money, Rules.Resource.Steel })
                {
                    UiParts.Picture(row, art.Of(r), "project-coin");
                    UiParts.Text(row, GameText.Number(cost.Of(r)), "project-cost");
                }
                UiParts.Text(c.price, $"{cost.hours:0} sa", "project-hours");
            }
            where = UiParts.Box(box, "project-where");
            Step("<", -1);
            place = UiParts.Text(where, "", "project-place");
            Step(">", 1);
            go = new Button(Begin) { name = "projectStart" };
            go.AddToClassList("project-go");
            box.Add(go);
            UiParts.Show(open, false);
            UiParts.Show(box, false);
        }

        void Step(string text, int by)
        {
            var b = new Button(() =>
            {
                if (cities.Count == 0) return;
                chosen = cities[(cities.IndexOf(chosen) + by + cities.Count) % cities.Count];
                sound.PlayPanel();
                Fill();
            }) { text = text };
            b.AddToClassList("step");
            where.Add(b);
        }

        void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }
            IsOpen = true;
            chosen = -1;
            sound.PlayPanel();
            Fill();
            UiParts.Show(box, true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UiParts.Show(box, false);
        }

        void Begin()
        {
            if (session.Order(Command.Project(Me, chosen)) == CommandResult.Ok) sound.PlayOrder(); else sound.PlayError();
            Fill();
        }

        /// <summary>Cities the next work could be built in, the safest first.</summary>
        void FindCities()
        {
            cities.Clear();
            for (int p = 0; p < World.ProvinceCount; p++)
                if (World.OwnerOf(p) == Me && World.Try(Command.Project(Me, p)) is CommandResult.Ok or CommandResult.TooExpensive) cities.Add(p);
            int Open(int p)
            {
                int sum = 0;
                foreach (int n in World.NeighborsOf(p)) if (World.OwnerOf(n) != Me) sum++;
                return sum;
            }
            cities.Sort((a, b) => Open(a) != Open(b) ? Open(a).CompareTo(Open(b)) : a.CompareTo(b));
            if (!cities.Contains(chosen)) chosen = cities.Count > 0 ? cities[0] : -1;
        }

        void Fill()
        {
            var w = World;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            int next = w.NextProject(Me);
            bool busy = w.ProjectOf(Me).Active;
            FindCities();
            // A match that has been won goes on without points.
            aim.text = w.Endless ? "Gelir ve uydu getirir" : $"Her biri zafere {Balance.ProjectPoints} puan";
            foreach (var c in cards) UiParts.Show(c.points, !w.Endless);
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                bool built = w.HasBuilt(Me, (Project)i), now = busy && i == next;
                UiParts.Show(c.done, built);
                UiParts.Show(c.bar, now);
                UiParts.Show(c.price, !built && !now);
                c.box.EnableInClassList("project-card--on", now);
                c.picture.EnableInClassList("project-picture--shut", !built && !now && (i != next || cities.Count == 0));
                if (!now) continue;
                c.fill.style.width = Length.Percent(ProjectText.Share(w, Me) * 100);
                c.left.text = ProjectText.Left(w, Me) + " kaldı";
            }
            bool choice = !busy && cities.Count > 0;
            UiParts.Show(where, choice);
            if (choice) place.text = data.provinces[chosen].name;
            var can = choice ? w.Try(Command.Project(Me, chosen)) : CommandResult.Invalid;
            go.text = next < 0 ? "Projelerin tamam"
                : busy ? next == (int)Project.Space ? "Uzay üssünü koru" : $"Önce {ProjectText.Name((Project)next).ToLowerInvariant()} bitsin"
                : can == CommandResult.Ok ? ProjectText.Order((Project)next)
                : can == CommandResult.TooExpensive ? "Kaynak yetmiyor"
                : w.GrownCities(Me) < Balance.ProjectCities ? $"Sanayisi dolu şehir {w.GrownCities(Me)}/{Balance.ProjectCities}"
                : next == (int)Project.Port ? "Sanayisi dolu kıyı şehri gerek" : "Sanayisi dolu boş şehir gerek";
            go.EnableInClassList("project-go--on", can == CommandResult.Ok);
        }

        /// <param name="cards">What may lie at the bottom; the button makes way for it on an upright screen.</param>
        public void Tick(bool visible, VisualElement[] cards)
        {
            visible &= World != null && World.HasProjects && World.Winner < 0 && !World.HasFallen(Me);
            if (!visible) Close();
            bool before = open.style.display == DisplayStyle.Flex;
            UiParts.Show(open, visible);
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (!visible || !(w > 0)) return;
            var safe = Screen.safeArea;
            float unit = w / Screen.width, left = safe.xMin * unit, right = (Screen.width - safe.xMax) * unit, bottom = safe.yMin * unit;
            bool tall = h > w;
            // Above the atom on an upright screen, beside it on a wide one.
            var goal = tall ? new Vector2(w - right - 160, h - bottom - 190 * FacePaint.K - Round - 62) : new Vector2(w - right - 150 * FacePaint.K - 160, h - bottom - 190 * FacePaint.K);
            foreach (var card in cards)
            {
                if (!card.ClassListContains("card--open")) continue;
                if (tall) goal.y = Mathf.Min(goal.y, card.layout.yMin - 2 * Round - 130 * FacePaint.K); else goal.x = Mathf.Min(goal.x, card.layout.xMin - Round - 204);
            }
            at = before ? Vector2.Lerp(at, goal, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime)) : goal;
            open.style.left = at.x;
            open.style.top = at.y;

            float from = top.worldBound.yMax;
            box.style.left = tall ? left + 12 : w - right - 12 - Mathf.Min(1000, w - left - right - 24);
            box.style.right = right + 12;
            box.style.top = from + 12;
            box.style.bottom = tall ? StyleKeyword.Null : bottom + 12;
            box.EnableInClassList("projects--tall", tall);

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            FindCities();
            bool may = cities.Count > 0 && World.Try(Command.Project(Me, chosen)) == CommandResult.Ok;
            badge.text = "!";
            UiParts.Show(badge, may);
            share.MarkDirtyRepaint();
            if (IsOpen) Fill();
        }

        /// <summary>How far the work is, around the button.</summary>
        void DrawShare(MeshGenerationContext context)
        {
            float part = World == null ? 0 : ProjectText.Share(World, Me);
            if (part <= 0) return;
            var p = context.painter2D;
            var r = share.contentRect;
            p.strokeColor = new Color(1, .8f, .32f);
            p.lineWidth = 9;
            p.BeginPath();
            p.Arc(r.center, r.width / 2 - 5, -90, -90 + 360 * part);
            p.Stroke();
        }
    }

    /// <summary>A tick; the game's font has none.</summary>
    public class TickIcon : VisualElement
    {
        public TickIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("tick-icon");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var r = contentRect;
                p.strokeColor = resolvedStyle.color;
                p.lineWidth = r.height * .17f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.x + r.width * .12f, r.y + r.height * .55f));
                p.LineTo(new Vector2(r.x + r.width * .4f, r.y + r.height * .82f));
                p.LineTo(new Vector2(r.x + r.width * .88f, r.y + r.height * .2f));
                p.Stroke();
            };
        }
    }

    /// <summary>A shield with a tick: planes that defend by themselves.</summary>
    public class ShieldIcon : VisualElement
    {
        public ShieldIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("shield-icon");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var r = contentRect;
                Vector2 At(float x, float y) => new(r.x + x * r.width, r.y + y * r.height);
                p.fillColor = new Color(.18f, .5f, .23f);
                p.strokeColor = new Color(.95f, .87f, .62f);
                p.lineWidth = r.height * .09f;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(At(.5f, .05f));
                p.LineTo(At(.92f, .19f));
                p.LineTo(At(.9f, .55f));
                p.BezierCurveTo(At(.86f, .76f), At(.68f, .9f), At(.5f, .96f));
                p.BezierCurveTo(At(.32f, .9f), At(.14f, .76f), At(.1f, .55f));
                p.LineTo(At(.08f, .19f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
                p.strokeColor = Color.white;
                p.lineWidth = r.height * .12f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(At(.3f, .5f));
                p.LineTo(At(.45f, .65f));
                p.LineTo(At(.71f, .36f));
                p.Stroke();
            };
        }
    }
}
