using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Trade on the screen: the button on the card of another country, what every route brings, and the news.</summary>
    public class TradeHud
    {
        const float Refresh = .5f;

        class Chip
        {
            public VisualElement box;
            public Label text;
            public bool used;
        }

        readonly VisualElement root, line, icon, words;
        readonly Button button;
        readonly Label word, gain, each, about, sum;
        readonly GameSession session;
        readonly MapView map;
        readonly Camera cam;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly AlarmBand band;
        readonly System.Action<Icon, int, string, bool> say;
        readonly System.Action<CommandResult> told;
        readonly List<Chip> chips = new();
        int province = -1;
        bool ends;
        float next;

        World World => session.World;
        int Me => session.Player;

        /// <param name="say">Icon, country or -1, text and whether it is bad.</param>
        public TradeHud(VisualElement root, VisualElement card, VisualElement log, GameSession session, MapView map, Camera cam, GameArt art, GameAudio sound, System.Action<Icon, int, string, bool> say, System.Action<CommandResult> told)
        {
            (this.root, this.session, this.map, this.cam, this.art, this.sound, this.say, this.told) = (root, session, map, cam, art, sound, say, told);
            var actions = card.Q(className: "actions");
            button = new Button(Press) { name = "tradeButton" };
            button.AddToClassList("action");
            button.AddToClassList("trade-button");
            icon = UiParts.Picture(button, art.Trader(false, 0), "trade-ride");
            word = UiParts.Text(button, "", "trade-word");
            actions.Add(button);
            words = UiParts.Box(actions, "trade-words");
            UiParts.Picture(words, art.Of(Icon.Money), "trade-money");
            var side = UiParts.Box(words, "trade-side");
            var row = UiParts.Box(side, "trade-row");
            gain = UiParts.Text(row, "", "trade-gain");
            each = UiParts.Text(row, "her saat, ikinize de", "trade-each");
            about = UiParts.Text(side, "", "trade-about");
            line = UiParts.Box(null, "log-line");
            line.AddToClassList("mission");
            UiParts.Picture(line, art.Of(Icon.Money), "log-icon");
            sum = UiParts.Text(line, "", "log-text");
            log.Insert(0, line);
            UiParts.Show(line, false);
            band = new AlarmBand(root, art);
            UiParts.Show(button, false);
            UiParts.Show(words, false);
            World.BidMade += OnBid;
            World.BidAnswered += OnAnswer;
            World.TradeOpened += OnOpened;
            World.TradeEnded += OnEnded;
            World.TradeChanged += OnChanged;
        }

        public void Dispose()
        {
            World.BidMade -= OnBid;
            World.BidAnswered -= OnAnswer;
            World.TradeOpened -= OnOpened;
            World.TradeEnded -= OnEnded;
            World.TradeChanged -= OnChanged;
        }

        string Place(int p) => map.Data.provinces[p].name;
        /// <summary>The player's own city first.</summary>
        string Ends(TradeRoute t) => $"{Place(t.CityOf(t.Of(Me) ? Me : t.A))} – {Place(t.CityOf(t.Of(Me) ? t.Other(Me) : t.B))}";
        static string Each(TradeRoute t) => GameText.Number(System.Math.Round(t.Gain));

        // ---- The card of a country ----

        /// <summary>The card shows this province now; -1 when it is closed.</summary>
        public void Select(int province)
        {
            this.province = province;
            next = 0;
            Fill();
        }

        public void Fill()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Refresh;
            var w = World;
            int other = province >= 0 ? w.OwnerOf(province) : Me;
            bool open = session.Playing && w.Winner < 0 && w.HasTrade && other != Me && !w.AtWar(Me, other) && !w.HasFallen(Me);
            var there = open ? w.TradeOf(Me, other) : null;
            TradeRoute route = null;
            var can = !open ? CommandResult.Invalid : there != null ? CommandResult.AlreadySo : w.PlanTrade(Me, province, out route);
            // An occupied city belongs to nobody yet who could trade there.
            open &= can is not (CommandResult.Invalid or CommandResult.NotYours);
            bool asked = false;
            foreach (var b in w.Bids) asked |= b.from == Me && b.to == other;
            map.Trades?.Offer(open && can == CommandResult.Ok ? route : null);
            UiParts.Show(button, open);
            UiParts.Show(words, open);
            if (!open) return;
            ends = there != null;
            var shown = there ?? route;
            UiParts.Show(icon, shown != null);
            if (shown != null) UiParts.SetPicture(icon, art.Trader(shown.Sea, 0));
            word.text = ends ? "Ticareti bitir" : asked ? "Cevap bekleniyor" : can switch { CommandResult.Ok => "Ticaret yap", CommandResult.TradeFull => "Yolların dolu", CommandResult.PartnerFull => "Yolları dolu", _ => "Ticaret yolu yok" };
            bool on = !ends && !asked && can == CommandResult.Ok;
            button.EnableInClassList("trade-button--on", on);
            button.SetEnabled(ends || on);
            UiParts.Show(gain, shown != null);
            UiParts.Show(each, shown != null);
            if (shown != null)
            {
                gain.text = (shown.Shut ? "−" : "+") + Each(shown);
                gain.EnableInClassList("trade-gain--lost", shown.Shut);
            }
            about.text = shown != null ? Ends(shown) + (shown.Shut ? " · yol kapalı" + Left(shown) : " · savaş açan kaybeder")
                : can == CommandResult.TradeFull ? w.HasBuilt(Me, Project.Port) ? $"En çok {Balance.TradeRoutes + 1} yolun olur" : $"En çok {Balance.TradeRoutes} yol, mega liman birini daha açar"
                : can == CommandResult.PartnerFull ? "Bu ülke daha fazla yol açamaz" : "Kara ya da deniz bağlantısı yok";
        }

        string Left(TradeRoute t) => t.ShutUntil > World.Time ? $", {Mathf.CeilToInt((float)((t.ShutUntil - World.Time) / World.Hour))} sa" : "";

        void Press()
        {
            if (province < 0) return;
            told(session.Order(ends ? Command.EndTrade(Me, World.OwnerOf(province)) : Command.Trade(Me, province)));
            next = 0;
            Fill();
        }

        // ---- On the map ----

        public void Tick(float zoom)
        {
            bool on = session.Playing && World.Winner < 0;
            int count = World.CountTrades(Me);
            UiParts.Show(line, on && count > 0);
            if (on && count > 0)
            {
                string text = $"Ticaret {count} yol · saatte +{GameText.Number(System.Math.Round(World.TradeIncomeOf(Me)))}";
                if (sum.text != text) sum.text = text;
            }
            band.Tick(on);
            foreach (var c in chips) c.used = false;
            if (on && map.Trades != null && root.panel != null)
                foreach (var w in map.Trades.Ways) if (!w.foreign) Put(w);
            foreach (var c in chips) UiParts.Show(c.box, c.used);
        }

        void Put(MapTrades.Way w)
        {
            // In the middle, or halfway to where the ship burns.
            float far = w.length * (w.route.Shut && w.route.Cut > .2 ? (float)w.route.Cut * .5f : .5f);
            Vector2 at = Seen(w.At(far, out _)), a = Seen(w.points[0]), b = Seen(w.points[^1]);
            if (Vector2.Distance(a, b) < 150) return;
            var way = (b - a).normalized;
            var side = new Vector2(-way.y, way.x);
            // Beside the line, on the upper or right side of it.
            if (side.x - side.y < 0) side = -side;
            at += new Vector2(side.x * 88, side.y * 52);
            var chip = chips.Find(c => !c.used);
            if (chip == null)
            {
                chip = new Chip { box = new VisualElement { pickingMode = PickingMode.Ignore } };
                chip.box.AddToClassList("plate");
                chip.box.AddToClassList("trade-chip");
                UiParts.Picture(chip.box, art.Of(Icon.Money), "trade-chip-icon");
                chip.text = UiParts.Text(chip.box, "", "plate-text");
                root.Insert(0, chip.box);
                chips.Add(chip);
            }
            chip.used = true;
            string text = (w.route.Shut ? "−" : "+") + Each(w.route);
            if (chip.text.text != text) chip.text.text = text;
            chip.box.EnableInClassList("plate--bad", w.route.Shut);
            (chip.box.style.left, chip.box.style.top, chip.box.style.opacity) = (at.x, at.y, w.alpha);
        }

        Vector2 Seen(Vector2 at)
        {
            var p = cam.WorldToScreenPoint(map.transform.TransformPoint(at));
            return RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(p.x, Screen.height - p.y));
        }

        // ---- News ----

        void OnBid(Bid bid)
        {
            if (bid.to == Me) sound.PlayOrder();
        }

        void OnAnswer(Bid bid, bool yes)
        {
            next = 0;
            if (bid.from == Me && !yes) say(Icon.Money, bid.to, "Ticareti reddetti", false);
        }

        void OnOpened(TradeRoute t)
        {
            next = 0;
            if (!t.Of(Me)) return;
            say(Icon.Money, t.Other(Me), $"Ticaret başladı, saatte +{Each(t)}", false);
            sound.PlayStar();
        }

        void OnEnded(TradeRoute t, int by)
        {
            next = 0;
            if (!t.Of(Me) || by == Me) return;
            int other = t.Other(Me);
            say(Icon.Money, other, World.AtWar(Me, other) ? $"Savaş çıktı, {Ends(t)} ticareti bitti" : by < 0 ? $"{Ends(t)} ticareti bitti, şehir el değiştirdi" : "Ticareti bitirdi", true);
        }

        void OnChanged(TradeRoute t, int by)
        {
            next = 0;
            if (by >= 0) map.Raid(t, by);
            if (t.Of(Me) && by >= 0)
            {
                band.Tell(Me, "Yük gemin vuruldu", $"{Ends(t)} yolu {Balance.TradePause:0} saat kapalı", false);
                sound.PlayHorn();
            }
            else if (by == Me) say(Icon.Warship, World.AtWar(Me, t.A) ? t.A : t.B, $"Yük gemisini vurdun, {Balance.TradePause:0} saat ticaret yok", false);
            else if (t.Of(Me)) say(Icon.Money, t.Other(Me), $"{Ends(t)} yolu {(t.Shut ? "kapandı" : "yeniden açıldı")}", t.Shut);
        }
    }
}
