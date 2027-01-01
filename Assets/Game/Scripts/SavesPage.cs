using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Menu page with the three matches against computers side by side.</summary>
    public class SavesPage
    {
        readonly GameSession session;
        readonly GameArt art;
        readonly string[] levels;
        readonly VisualElement grid;

        public readonly VisualElement Page;
        /// <summary>Go on with a save, start a match in an empty one.</summary>
        public Action<int> Play, Fresh;
        /// <summary>The match on the screen has been deleted.</summary>
        public Action Deleted;
        public Action Back;

        public SavesPage(GameSession session, GameArt art, string[] levels)
        {
            (this.session, this.art, this.levels) = (session, art, levels);
            Page = FriendPages.Page("menuSaves");
            Page.AddToClassList("menu-page--full");
            FriendPages.Head(Page, "KAYITLARIM", () => Back());
            grid = UiParts.Box(Page, "slots");
        }

        public void Fill()
        {
            grid.Clear();
            for (int i = 0; i < SaveFile.Slots; i++)
            {
                VisualElement card;
                try
                {
                    card = Card(i, SaveFile.Read(i));
                }
                catch (Exception e)
                {
                    // One bad save must not keep the whole page, and the way back to it, shut.
                    Debug.LogException(e);
                    card = Broken(i);
                }
                grid.Add(card);
            }
        }

        /// <summary>A save that cannot be shown can still be deleted.</summary>
        VisualElement Broken(int slot)
        {
            var card = UiParts.Box(null, "slot");
            card.name = "slot" + slot;
            card.EnableInClassList("slot--last", slot == SaveFile.Slot);
            UiParts.Text(card, "Bu kayıt açılamıyor", "slot-broken");
            Trash(card, slot, "", 0, Difficulty.Normal, null);
            return card;
        }

        VisualElement Card(int slot, byte[] save)
        {
            var card = UiParts.Box(null, "slot");
            card.name = "slot" + slot;
            if (save == null)
            {
                var plus = new Button(() => Fresh(slot)) { name = "slotNew" + slot };
                plus.AddToClassList("slot-new");
                plus.generateVisualContent += Dashes;
                UiParts.Picture(plus, art.Of(Icon.Capture), "card-new-icon");
                UiParts.Text(plus, "YENİ OYUN", "card-new-text");
                UiParts.Text(plus, "Boş kayıt", "card-info");
                card.Add(plus);
                return card;
            }

            bool readable = session.CanRead(save);
            World world = null;
            MapData on = null;
            int country = 0;
            var level = Difficulty.Normal;
            if (readable)
            {
                try
                {
                    world = session.Preview(save, out country, out level, out on);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Kayıt gösterilemedi: " + e.Message);
                }
            }
            if (world == null) return Broken(slot);
            bool last = slot == SaveFile.Slot;
            card.EnableInClassList("slot--last", last);
            Picture(card, on, world, country);
            Foot(card, on, world, country, level, slot);
            var play = new Button(() => Play(slot)) { name = "slotPlay" + slot };
            play.AddToClassList("slot-play");
            card.Add(play);
            if (last) UiParts.Text(card, "SON OYNANAN", "slot-ribbon");
            Trash(card, slot, on.countries[country].name, country, level, world);
            return card;
        }

        void Trash(VisualElement card, int slot, string name, int country, Difficulty level, World world)
        {
            var trash = new Button(() => Ask(card, slot, name, country, level, world)) { name = "slotDelete" + slot };
            trash.AddToClassList("slot-trash");
            trash.Add(new Glyph(Glyph.Kind.Trash));
            card.Add(trash);
        }

        /// <summary>Styles know no dashed borders.</summary>
        static void Dashes(MeshGenerationContext context)
        {
            const float Dash = 14, Gap = 9;
            var r = context.visualElement.contentRect;
            var pen = context.painter2D;
            pen.strokeColor = new Color32(75, 87, 94, 255);
            pen.lineWidth = 3;
            pen.BeginPath();
            void Side(Vector2 from, Vector2 to)
            {
                float length = Vector2.Distance(from, to);
                var way = (to - from) / length;
                for (float at = 0; at < length; at += Dash + Gap)
                {
                    pen.MoveTo(from + way * at);
                    pen.LineTo(from + way * Mathf.Min(at + Dash, length));
                }
            }
            Vector2 a = r.min + Vector2.one * 2, c = r.max - Vector2.one * 2, b = new Vector2(c.x, a.y), d = new Vector2(a.x, c.y);
            Side(a, b);
            Side(b, c);
            Side(c, d);
            Side(d, a);
            pen.Stroke();
        }

        void Picture(VisualElement card, MapData data, World world, int country)
        {
            var home = Vector2.zero;
            foreach (var p in data.provinces) if (p.capital && p.country == country) home = new Vector2(p.x, p.y);
            var map = new OwnerMap(data).Look(home, 14).Own(world.OwnerOf);
            map.AddToClassList("card-map");
            // The two strongest armies near home.
            var armies = new List<Army>();
            foreach (var a in world.Armies) if (a.Owner == country && !a.IsFleet) armies.Add(a);
            armies.Sort((a, b) => b.Size.CompareTo(a.Size));
            var taken = new List<Vector2>();
            foreach (var a in armies)
            {
                var at = new Vector2(data.provinces[a.From].x, data.provinces[a.From].y);
                if (taken.Count == 2) break;
                if (Mathf.Abs(at.x - home.x) > 5 || Mathf.Abs(at.y - home.y) > 5 || taken.Exists(t => (t - at).magnitude < 3)) continue;
                taken.Add(at);
                var plate = FriendPages.Troops(art, country, a.Size, a.CountOf(Unit.Tank) > 0 ? Icon.Tank : Icon.Infantry);
                plate.AddToClassList("troops--own");
                map.Pin(plate, at);
            }
            card.Add(map);
        }

        void Foot(VisualElement card, MapData data, World world, int country, Difficulty level, int slot)
        {
            var foot = UiParts.Box(card, "slot-foot");
            UiParts.Picture(foot, art.Flag(country), "slot-flag");
            var texts = UiParts.Box(foot, "slot-texts");
            var line = UiParts.Box(texts, "slot-line");
            UiParts.Text(line, data.countries[country].name, "slot-name");
            UiParts.Text(line, $"{levels[(int)level]} · {When(SaveFile.PlayedAt(slot))}", "slot-when");
            line = UiParts.Box(texts, "slot-line");
            int own = ScenarioText.Points(world, country), goal = world.Endless ? world.ProvinceCount : Balance.VictoryProvinces;
            UiParts.Text(line, session.DayText(world.Time) + " · ", "slot-day");
            UiParts.Text(line, world.Winner < 0 ? $"{own}/{goal} {ScenarioText.Unit(world)}" : world.Winner == country ? "Kazandın" : $"{data.countries[world.Winner].name} kazandı", "slot-count");
            var bar = UiParts.Box(texts, "slot-bar");
            UiParts.Box(bar, "slot-fill").style.width = Length.Percent(Mathf.Clamp01((float)own / goal) * 100);
        }

        static string When(DateTime at)
        {
            int days = (DateTime.Now.Date - at.Date).Days;
            return days <= 0 ? "bugün" : days == 1 ? "dün" : $"{days} gün önce";
        }

        void Ask(VisualElement card, int slot, string name, int country, Difficulty level, World world)
        {
            grid.Query(className: "slot-ask").ForEach(a => a.RemoveFromHierarchy());
            var ask = UiParts.Box(card, "slot-ask");
            ask.pickingMode = PickingMode.Position;
            if (world != null) UiParts.Picture(ask, art.Flag(country), "slot-ask-flag");
            UiParts.Text(ask, world == null ? "Kayıt silinsin mi?" : $"{name} silinsin mi?", "slot-ask-title");
            UiParts.Text(ask, world == null ? "Geri gelmez." : $"{session.DayText(world.Time)}, {world.CountProvinces(country)} eyalet. Geri gelmez.", "slot-when");
            var row = UiParts.Box(ask, "slot-ask-row");
            Button Choice(string text, string name, string style, Action action)
            {
                var button = new Button(action) { text = text, name = name };
                button.AddToClassList("menu-item");
                button.AddToClassList("slot-ask-button");
                button.AddToClassList(style);
                row.Add(button);
                return button;
            }
            Choice("VAZGEÇ", "slotKeep", "slot-ask-keep", ask.RemoveFromHierarchy);
            Choice("SİL", "slotRemove", "menu-item--warn", () => Remove(slot, world, country, level));
        }

        void Remove(int slot, World world, int country, Difficulty level)
        {
            bool shown = session.Playing && !session.WithFriends && slot == session.Slot;
            if (world != null) session.Tell(shown ? session.World : world, country, level);
            // Forgotten first, or it would be saved again on the way out.
            if (shown) session.Drop();
            SaveFile.Delete(slot);
            if (shown) Deleted(); else Fill();
        }
    }
}
