using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Small plates on the map from close up: how badly a refinery is hit and when it is whole again, and which harbour is closed, which city is about to rise.</summary>
    public class WorksPlates
    {
        enum Kind { Works, Harbour, People, Project, Guard }

        class Plate
        {
            public VisualElement box, clock, bar, fill, icon;
            public Label text, time, more;
        }

        readonly VisualElement root;
        readonly GameSession session;
        readonly MapView map;
        readonly Camera cam;
        readonly GameArt art;
        readonly Dictionary<(int province, Kind kind), Plate> plates = new();
        readonly List<(int, Kind)> gone = new();

        public WorksPlates(VisualElement root, GameSession session, MapView map, Camera cam, GameArt art) => (this.root, this.session, this.map, this.cam, this.art) = (root, session, map, cam, art);

        public void Tick(float zoom)
        {
            var w = session.World;
            bool near = zoom < MapLabels.CloseFrom && session.Playing;
            if (Time.unscaledTime >= nextGuards) FindGuards();
            if (near)
                for (int p = 0; p < w.ProvinceCount; p++)
                {
                    if (Grows(p)) Project(p);
                    if (!w.Knows(session.Player, w.OwnerOf(p))) continue;
                    if (guards.TryGetValue(p, out var planes)) Guard(p, planes.out_, planes.ready);
                    if (w.DamageOf(p) > 0 && !map.Cities.Untouched(p)) Damage(p);
                    if (w.BlockaderOf(p) >= 0) Harbour(p);
                    if (Angry(p)) People(p);
                }
            foreach (var (key, plate) in plates)
            {
                var (p, kind) = key;
                if (near && kind == Kind.Project ? Grows(p) : near && w.Knows(session.Player, w.OwnerOf(p)) && (kind == Kind.Guard ? guards.ContainsKey(p) : kind == Kind.Harbour ? w.BlockaderOf(p) >= 0 : kind == Kind.People ? Angry(p) : w.DamageOf(p) > 0)) continue;
                plate.box.RemoveFromHierarchy();
                gone.Add(key);
            }
            foreach (var key in gone) plates.Remove(key);
            gone.Clear();
        }

        /// <summary>Own bases whose planes are out to defend the country, or wait for the guns: how many are out and ready.</summary>
        readonly Dictionary<int, (int out_, int ready)> guards = new();
        float nextGuards;

        void FindGuards()
        {
            nextGuards = Time.unscaledTime + .4f;
            guards.Clear();
            var w = session.World;
            if (!session.Playing) return;
            for (int p = 0; p < w.ProvinceCount; p++)
            {
                if (w.OwnerOf(p) != session.Player) continue;
                int away = w.GuardsOut(p);
                if (away > 0 || w.GuardWaits(p)) guards[p] = (away, w.PlanesReady(p));
            }
        }

        void Guard(int p, int away, int ready)
        {
            if (map.Cities.Hangar(p) is not { } hangar) return;
            var plate = Of(p, Kind.Guard, null);
            bool waits = away == 0;
            Say(plate.text, waits ? $"{ready} uçak bekliyor" : $"{away} uçak");
            Say(plate.more, waits ? "önce topçu" : ready > 0 ? $"{ready} yedek" : "");
            plate.box.EnableInClassList("plate--guard", !waits);
            plate.box.EnableInClassList("plate--wait", waits);
            Place(plate, hangar - new Vector2(0, map.Cities.ScaleOf(p) * .72f));
        }

        bool Grows(int p) => session.World.IsSite(p) && session.World.KnowsProject(session.Player, session.World.OwnerOf(p), (Rules.Project)session.World.ProjectIn(p));

        /// <summary>What is being built there and how long it still takes.</summary>
        void Project(int p)
        {
            var w = session.World;
            var plate = Of(p, Kind.Project, null);
            int c = w.OwnerOf(p);
            Say(plate.text, ProjectText.Name((Rules.Project)w.ProjectIn(p)));
            Say(plate.time, ProjectText.Left(w, c) + " kaldı");
            plate.fill.style.width = Length.Percent(ProjectText.Share(w, c) * 100);
            plate.box.EnableInClassList("plate--bad", w.ProjectIn(p) == (int)Rules.Project.Space && c != session.Player && !w.Knows(session.Player, c) || w.AtWar(c, session.Player));
            Place(plate, map.Cities.ProjectOf(p) - new Vector2(0, map.Cities.ScaleOf(p) * .58f));
        }

        void Damage(int p)
        {
            var w = session.World;
            var plate = Of(p, Kind.Works, art.Of(w.SpecialtyOf(p)));
            float damage = (float)w.DamageOf(p);
            Say(plate.text, "−%" + Mathf.RoundToInt(damage * 100));
            Say(plate.time, Mathf.CeilToInt((float)(w.RepairLeft(p) / World.Hour)) + " sa");
            plate.fill.style.width = Length.Percent((1 - damage) * 100);
            Place(plate, map.Cities.WorksOf(p) - new Vector2(0, map.Cities.ScaleOf(p) * .62f));
        }

        void Harbour(int p)
        {
            var w = session.World;
            var plate = Of(p, Kind.Harbour, art.Of(Icon.Warship));
            Say(plate.text, $"Abluka −%{(1 - Balance.BlockadeYield) * 100:0}");
            plate.box.EnableInClassList("plate--bad", w.OwnerOf(p) == session.Player);
            var (x, y) = w.HarbourOf(p);
            var harbour = MapTurn.In(new Vector2((float)x, (float)y) / (float)GameSession.KilometresPerUnit);
            // On the side away from the works, so that it does not cover them.
            bool above = w.HasWorks(p) && map.Cities.WorksOf(p).y < harbour.y;
            Place(plate, harbour + new Vector2(0, (above ? 1.2f : -1.2f) * (float)(Balance.BlockadeRange / GameSession.KilometresPerUnit)));
        }

        bool Angry(int p) => session.World.InRevolt(p) || session.World.UnrestOf(p) >= Balance.Restless || session.World.InciterOf(p) >= 0;

        /// <summary>How long it is until the city rises, or until rebels nobody fights take it.</summary>
        void People(int p)
        {
            var w = session.World;
            var plate = Of(p, Kind.People, art.City("isyan-yuz"));
            bool rises = w.InRevolt(p), stirred = w.InciterOf(p) >= 0;
            double left = !rises ? w.RevoltLeft(p) : w.GarrisonOf(p) == 0 ? w.TakeoverLeft(p) : -1;
            Say(plate.text, rises ? "İsyan" : left < 0 ? "Sakinleşiyor" : stirred ? "Kışkırtılıyor" : "Huzursuz");
            UiParts.Show(plate.icon, stirred && left >= 0);
            UiParts.Show(plate.clock, left >= 0);
            UiParts.Show(plate.time, left >= 0);
            if (left >= 0) Say(plate.time, Mathf.CeilToInt((float)(left / World.Hour)) + " sa");
            plate.box.EnableInClassList("plate--bad", rises || stirred && left >= 0);
            plate.box.EnableInClassList("plate--calm", !rises && left < 0);
            Place(plate, MapTurn.In(map.PointOf(p)) - new Vector2(0, map.BelowArmy(p)));
        }

        static void Say(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }

        Plate Of(int province, Kind kind, Sprite picture)
        {
            if (plates.TryGetValue((province, kind), out var plate)) return plate;
            plate = new Plate { box = new VisualElement { pickingMode = PickingMode.Ignore } };
            plate.box.AddToClassList("plate");
            plate.box.EnableInClassList("plate--bad", kind == Kind.Works);
            if (kind == Kind.Project)
            {
                plate.box.AddToClassList("project-plate");
                plate.text = UiParts.Text(plate.box, "", "project-plate-name");
                plate.bar = UiParts.Box(plate.box, "project-bar");
                plate.fill = UiParts.Box(plate.bar, "project-fill");
                plate.time = UiParts.Text(plate.bar, "", "project-left");
                root.Insert(0, plate.box);
                return plates[(province, kind)] = plate;
            }
            var row = UiParts.Box(plate.box, "plate-row");
            if (kind == Kind.Guard) row.Add(new ShieldIcon());
            if (picture) plate.icon = UiParts.Picture(row, picture, "plate-icon");
            plate.text = UiParts.Text(row, "", "plate-text");
            if (kind == Kind.Guard) plate.more = UiParts.Text(row, "", "plate-more");
            else if (kind != Kind.Harbour)
            {
                row.Add(plate.clock = new ClockIcon());
                plate.time = UiParts.Text(row, "", "plate-time");
            }
            if (kind == Kind.Works)
            {
                plate.bar = UiParts.Box(plate.box, "plate-bar");
                plate.fill = UiParts.Box(plate.bar, "plate-fill");
            }
            // Under every panel.
            root.Insert(0, plate.box);
            return plates[(province, kind)] = plate;
        }

        /// <param name="at">In the upright layer.</param>
        void Place(Plate plate, Vector2 at)
        {
            if (root.panel == null) return;
            var seen = cam.WorldToScreenPoint(map.transform.TransformPoint(MapTurn.Out(at)));
            var q = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(seen.x, Screen.height - seen.y));
            plate.box.style.left = q.x;
            plate.box.style.top = q.y;
        }
    }
}
