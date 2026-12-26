using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Building and training part of the province card. Visible only for the player's own land.</summary>
    public class EconomyPanel
    {
        class Tile
        {
            public Button button;
            public VisualElement price, needs;
            public VisualElement[] costRows, pips;
            public Label[] costs;
            public Label time, count;
        }

        class OrderRow
        {
            public VisualElement row, picture, fill;
            public Label time;
        }

        readonly GameSession session;
        readonly GameArt art;
        readonly VisualElement box, buildingRow, unitRow;
        readonly Button buildingTab, unitTab;
        readonly Tile[] buildings = new Tile[Balance.BuildingCount], units = new Tile[Balance.UnitCount];
        readonly OrderRow construction, training;
        int province = -1;

        public EconomyPanel(VisualElement root, GameSession session, GameArt art, GameAudio sound)
        {
            this.session = session;
            this.art = art;
            box = root.Q("economy");
            buildingRow = root.Q("buildingRow");
            unitRow = root.Q("unitRow");
            buildingTab = root.Q<Button>("buildingTab");
            unitTab = root.Q<Button>("unitTab");
            buildingTab.Insert(0, UiParts.Picture(null, art.Of(Icon.Hammer), "tab-icon"));
            unitTab.Insert(0, UiParts.Picture(null, art.Of(Icon.Manpower), "tab-icon"));
            buildingTab.clicked += () => ShowTab(false);
            unitTab.clicked += () => ShowTab(true);
            var orders = root.Q("orders");
            construction = MakeOrder(orders);
            training = MakeOrder(orders);
            for (int i = 0; i < buildings.Length; i++)
            {
                var b = (Building)i;
                buildings[i] = MakeTile(buildingRow, GameText.Of(b), art.Of(b), () => { if (session.Order(Command.Build(session.Player, province, b)) == CommandResult.Ok) sound.PlayBuilding(); });
                buildings[i].pips = new VisualElement[Balance.MaxLevel];
                var pips = UiParts.Box(null, "pips");
                for (int k = 0; k < Balance.MaxLevel; k++) buildings[i].pips[k] = UiParts.Box(pips, "pip");
                buildings[i].button.Insert(2, pips);
            }
            for (int i = 0; i < units.Length; i++)
            {
                var u = (Unit)i;
                units[i] = MakeTile(unitRow, GameText.Of(u), art.Of(u), () => { if (session.Order(Command.Train(session.Player, province, u)) == CommandResult.Ok) sound.PlayOrder(); });
                units[i].count = UiParts.Text(units[i].button, "", "tile-count");
                units[i].needs = UiParts.Picture(units[i].button, art.Of(Balance.TrainedIn(u)), "tile-needs");
            }
            ShowTab(false);
        }

        Tile MakeTile(VisualElement row, string name, Sprite picture, Action click)
        {
            var tile = new Tile { button = new Button(click), costs = new Label[Balance.ResourceCount], costRows = new VisualElement[Balance.ResourceCount] };
            tile.button.AddToClassList("tile");
            UiParts.Picture(tile.button, picture, "tile-picture");
            UiParts.Text(tile.button, name, "tile-name");
            tile.price = UiParts.Box(tile.button, "price");
            for (int r = 0; r < tile.costs.Length; r++)
            {
                tile.costRows[r] = UiParts.Box(tile.price, "cost");
                UiParts.Picture(tile.costRows[r], art.Of((Rules.Resource)r), "cost-icon");
                tile.costs[r] = UiParts.Text(tile.costRows[r], "", "cost-text");
            }
            tile.time = UiParts.Text(tile.price, "", "tile-time");
            row.Add(tile.button);
            return tile;
        }

        static OrderRow MakeOrder(VisualElement parent)
        {
            var order = new OrderRow { row = UiParts.Box(parent, "order") };
            order.picture = UiParts.Box(order.row, "order-icon");
            order.fill = UiParts.Box(UiParts.Box(order.row, "order-bar"), "order-fill");
            order.time = UiParts.Text(order.row, "", "order-time");
            return order;
        }

        void ShowTab(bool showUnits)
        {
            UiParts.Show(buildingRow, !showUnits);
            UiParts.Show(unitRow, showUnits);
            buildingTab.EnableInClassList("tab--active", !showUnits);
            unitTab.EnableInClassList("tab--active", showUnits);
        }

        public Button TileOf(Building b) => buildings[(int)b].button;

        public void Select(int index)
        {
            province = index;
            UiParts.Show(box, index >= 0);
            Refresh();
        }

        public void Refresh()
        {
            if (province < 0) return;
            var w = session.World;
            var building = w.ConstructionOf(province);
            var unit = w.TrainingOf(province);
            bool coast = w.HasHarbour(province);
            UiParts.Show(buildings[(int)Building.Shipyard].button, coast);
            UiParts.Show(units[(int)Unit.Warship].button, coast);
            for (int i = 0; i < buildings.Length; i++)
            {
                int level = w.LevelOf(province, (Building)i);
                for (int k = 0; k < Balance.MaxLevel; k++) buildings[i].pips[k].EnableInClassList("pip--on", k < level);
                SetCost(buildings[i], level >= Balance.MaxLevel ? (Cost?)null : w.CostOf(session.Player, (Building)i, level + 1), !building.Active);
            }
            for (int i = 0; i < units.Length; i++)
            {
                int level = w.LevelOf(province, Balance.TrainedIn((Unit)i)), count = w.UnitsOf(province, (Unit)i);
                UiParts.Show(units[i].needs, level == 0);
                UiParts.Show(units[i].count, count > 0);
                units[i].count.text = count.ToString();
                SetCost(units[i], level == 0 ? (Cost?)null : w.CostOf(session.Player, (Unit)i, level), !unit.Active);
            }
            SetOrder(construction, building, building.Active ? art.Of((Building)building.what) : null);
            SetOrder(training, unit, unit.Active ? art.Of((Unit)unit.what) : null);
        }

        void SetCost(Tile tile, Cost? cost, bool free)
        {
            tile.button.SetEnabled(free && cost.HasValue && session.World.CanAfford(session.Player, cost.Value));
            UiParts.Show(tile.price, cost.HasValue);
            if (!cost.HasValue) return;
            tile.time.text = GameText.Duration(cost.Value.hours * World.Hour);
            for (int r = 0; r < tile.costs.Length; r++)
            {
                double amount = cost.Value.Of((Rules.Resource)r);
                UiParts.Show(tile.costRows[r], amount > 0);
                tile.costs[r].text = GameText.Number(amount);
                tile.costs[r].EnableInClassList("cost-text--missing", session.World.StockOf(session.Player, (Rules.Resource)r) < amount);
            }
        }

        void SetOrder(OrderRow row, Order order, Sprite picture)
        {
            UiParts.Show(row.row, order.Active);
            if (!order.Active) return;
            double now = session.World.Time;
            UiParts.SetPicture(row.picture, picture);
            row.time.text = GameText.Duration(order.end - now);
            row.fill.style.width = Length.Percent((float)((now - order.start) / (order.end - order.start) * 100));
        }
    }
}
