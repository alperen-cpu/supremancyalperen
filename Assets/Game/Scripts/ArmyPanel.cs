using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Card of the selected army: what it has, how it is doing, and how many units the next order sends.</summary>
    public class ArmyPanel
    {
        class Tile
        {
            public VisualElement box, buttons;
            public Label count;
        }

        // Uçak ordu yürüyüşüne katılmaz.
        static readonly Unit[] Kinds = { Unit.Infantry, Unit.Tank, Unit.Artillery, Unit.AirDefence, Unit.Warship };

        readonly GameSession session;
        readonly MapData data;
        readonly GameArt art;
        readonly VisualElement card, flag, health, foes, foeFlag, road;
        readonly Label hint, title, status, healthText, foeRound, roadTime, roadClock;
        readonly VisualElement rank, badge;
        readonly Label rankName, rankForce, rankNext;
        readonly VisualElement[] wins = new VisualElement[Balance.WinsFor(Balance.MostArmyRank)];
        readonly Button province, recall;
        readonly Label recallText;
        readonly Tile[] tiles = new Tile[Balance.UnitCount];
        readonly Label[] foeCounts = new Label[Balance.UnitCount];
        readonly int[] send = new int[Balance.UnitCount], known = new int[Balance.UnitCount];

        public Army Army { get; private set; }

        /// <summary>Another card lies in its place for a while.</summary>
        public bool Covered { set => card.EnableInClassList("card--open", Army != null && !value); }

        public ArmyPanel(VisualElement root, GameSession session, MapData data, GameArt art, Action close, Action<int> openProvince, Action<Army> callBack)
        {
            this.session = session;
            this.data = data;
            this.art = art;
            card = root.Q("armyCard");
            flag = root.Q("armyFlag");
            title = root.Q<Label>("armyTitle");
            status = root.Q<Label>("armySide");
            health = root.Q("armyHealth");
            healthText = root.Q<Label>("armyHealthText");
            root.Q<Button>("armyClose").clicked += close;
            province = root.Q<Button>("armyProvince");
            province.clicked += () => openProvince(Army.From);
            province.Insert(0, UiParts.Picture(null, art.Of(Icon.Hammer), "tab-icon"));

            recall = root.Q<Button>("armyRecall");
            recall.clicked += () => callBack(Army);
            recall.Insert(0, new BackIcon());
            recallText = root.Q<Label>("armyRecallText");

            var row = root.Q("armyUnits");
            foreach (var u in Kinds)
            {
                int i = (int)u;
                var tile = tiles[i] = new Tile { box = UiParts.Box(row, "army-tile") };
                UiParts.Picture(tile.box, art.Of(u), "army-picture");
                var side = UiParts.Box(tile.box, "army-side");
                tile.count = UiParts.Text(side, "", "army-count");
                tile.buttons = UiParts.Box(side, "army-buttons");
                Step(tile.buttons, "−", i, -1);
                Step(tile.buttons, "+", i, 1);
            }

            rank = UiParts.Box(row, "army-rank");
            badge = UiParts.Box(rank, "army-badge");
            var about = UiParts.Box(rank, "army-rank-side");
            var head = UiParts.Box(about, "army-rank-head");
            rankName = UiParts.Text(head, "", "army-rank-name");
            rankForce = UiParts.Text(head, "", "army-rank-force");
            var bar = UiParts.Box(about, "army-wins");
            for (int i = 0; i < wins.Length; i++) wins[i] = UiParts.Box(bar, "army-win");
            rankNext = UiParts.Text(about, "", "army-rank-next");

            foes = root.Q("armyFoes");
            UiParts.Picture(foes, art.Of(Icon.War), "order-icon");
            foeFlag = UiParts.Box(foes, "log-flag");
            foreach (var u in Kinds)
            {
                var pair = UiParts.Box(foes, "cost");
                UiParts.Picture(pair, art.Of(u), "order-icon");
                foeCounts[(int)u] = UiParts.Text(pair, "", "foe-text");
            }
            UiParts.Box(foes, "space");
            foeRound = UiParts.Text(foes, "", "order-time");

            road = root.Q("armyRoad");
            UiParts.Picture(road, art.Of(Icon.Capture), "order-icon");
            roadTime = UiParts.Text(road, "", "road-time");
            roadClock = UiParts.Text(road, "", "order-time");
            hint = root.Q<Label>("armyHint");
        }

        void Step(VisualElement parent, string text, int unit, int by)
        {
            var button = new Button(() =>
            {
                send[unit] = Mathf.Clamp(send[unit] + by, 0, Army.CountOf((Unit)unit));
                Refresh();
            }) { text = text };
            button.AddToClassList("step");
            parent.Add(button);
        }

        public void Select(Army army)
        {
            Army = army;
            if (army != null) SendAll();
            card.EnableInClassList("card--open", army != null);
            Refresh();
        }

        /// <summary>Units the next order takes along.</summary>
        public int[] Send => send;

        void SendAll()
        {
            for (int i = 0; i < send.Length; i++) send[i] = known[i] = Army.CountOf((Unit)i);
        }

        public void Refresh()
        {
            if (Army == null) return;
            var w = session.World;
            bool mine = Army.Owner == session.Player, fighting = Army.Battle != null;
            for (int i = 0; i < known.Length; i++)
                if (known[i] != Army.CountOf((Unit)i)) { SendAll(); break; }

            UiParts.SetPicture(flag, art.Flag(Army.Owner));
            title.text = Army.IsFleet ? (Army.UnderWay ? "→ " : "") + Name(Army.From) + " açıkları" : Army.OnRoad ? $"{Name(Army.From)} → {Name(Army.Target)}" : Name(Army.From);
            var side = Sides.Of(w, session.Player, Army.Owner);
            status.text = data.countries[Army.Owner].name + (Army.IsFleet ? side == Side.Own ? " donanması" : side == Side.Ally ? " · Müttefik donanma" : " · Düşman donanma" : side == Side.Own ? " ordusu" : side == Side.Ally ? " · Müttefik ordu" : " · Düşman ordu");
            double boarding = w.BoardingLeft(Army);
            if (w.AtSea(Army)) status.text += boarding > 0 ? $" · Gemiye biniyor, {GameText.Duration(boarding)}" : " · Denizde";
            status.style.color = Color.Lerp(side.Bright(), Color.white, .25f);
            float share = (float)w.HealthOf(Army);
            health.style.width = Length.Percent(share * 100);
            health.EnableInClassList("order-fill--low", share < .4f);
            healthText.text = "%" + Mathf.RoundToInt(share * 100);

            bool canSplit = mine && !fighting && !Army.OnRoad && !Army.UnderWay && Army.Size > 1;
            foreach (var u in Kinds)
            {
                int i = (int)u, have = Army.CountOf(u);
                UiParts.Show(tiles[i].box, have > 0);
                UiParts.Show(tiles[i].buttons, canSplit);
                tiles[i].count.text = send[i] < have ? $"{send[i]} / {have}" : have.ToString();
            }

            UiParts.Show(rank, !Army.IsFleet);
            if (!Army.IsFleet)
            {
                UiParts.Show(badge, Army.Rank > 0);
                if (Army.Rank > 0) UiParts.SetPicture(badge, art.Badge(Army.Rank));
                rankName.text = RankText.Name(Army.Rank);
                rankForce.text = Army.Rank > 0 ? RankText.Force(Army.Rank) : "";
                rankNext.text = RankText.Next(Army);
                for (int i = 0; i < wins.Length; i++) wins[i].EnableInClassList("army-win--on", i < Army.Wins);
            }

            UiParts.Show(foes, fighting);
            if (fighting) RefreshFoes(w);

            UiParts.Show(road, mine && (Army.OnRoad || Army.UnderWay) && !fighting);
            double left = w.TimeLeft(Army);
            roadTime.text = GameText.Duration(left);
            roadClock.text = session.ClockText(w.Time + left);
            UiParts.Show(hint, mine);
            hint.text = Army.IsFleet ? $"Göndermek için denize ya da limana dokun, sonra Gönder'e bas\nDenizde {w.FleetRangeOf(Army.Owner):0}, kıyıda {Balance.CoastRange:0} km içindeki düşmanı her saat vurur" + (share < .995f ? w.InHarbour(Army) ? "\nLimanda onarılıyor" : "\nKendi limanında onarılır" : "") : fighting ? "Çekilmek için güvenli bir yere dokun, sonra Gönder'e bas. Çıkarken bir tur hasar yersin" : w.AtSea(Army) ? "Denizde iki kat hasar yer, uçaklara dikkat et" : "Göndermek için haritada hedefe dokun, sonra Gönder'e bas";
            if (Army.CountOf(Unit.Artillery) > 0) hint.text += $"\nTopçu dururken {w.ShellRangeOf(Army.Owner):0} km içindeki en yakın düşmanı her saat vurur";
            // What a crowd loses is told where the player can still split it.
            hint.text += Army.Size > Balance.CrowdFrom ? $"\n{Balance.CrowdFrom} birlikten sonrası çeyrek güçle vurur{(Army.Size > Balance.PressFrom ? $"\nKalabalık: savaşta {Balance.Pressed(Army.Size):0.#} kat hasar yer" : "")} · Bakım {Army.Size * w.UpkeepOf(Army.Owner, Army.IsFleet ? Unit.Warship : Unit.Infantry):0} para/saat" : $"\nBakım {Army.Size * w.UpkeepOf(Army.Owner, Army.IsFleet ? Unit.Warship : Unit.Infantry):0} para/saat";
            UiParts.Show(recall, mine && w.MayRecall(Army));
            recallText.text = fighting ? "Geri çekil" : "Geri çağır";
            UiParts.Show(province, mine && !Army.IsFleet && !Army.OnRoad && w.OwnerOf(Army.From) == Army.Owner);
        }

        void RefreshFoes(World w)
        {
            int country = -1;
            var sum = new int[Balance.UnitCount];
            foreach (var a in Army.Battle.Armies)
            {
                if (!w.AtWar(a.Owner, Army.Owner)) continue;
                if (country < 0) country = a.Owner;
                foreach (var u in Kinds) sum[(int)u] += a.CountOf(u);
            }
            if (country >= 0) UiParts.SetPicture(foeFlag, art.Flag(country));
            foreach (var u in Kinds)
            {
                UiParts.Show(foeCounts[(int)u].parent, sum[(int)u] > 0);
                foeCounts[(int)u].text = sum[(int)u].ToString();
            }
            foeRound.text = GameText.Duration(Army.Battle.NextRound - w.Time);
        }

        string Name(int index) => data.provinces[index].name;
    }
}
