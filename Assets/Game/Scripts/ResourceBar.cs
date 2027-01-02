using Game.Rules;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The four stocks of the player and their hourly income.</summary>
    public class ResourceBar
    {
        readonly GameSession session;
        readonly Label[] amounts = new Label[Balance.ResourceCount], incomes = new Label[Balance.ResourceCount];

        readonly VisualElement budget;
        readonly Label[] sums = new Label[4];
        readonly Label hint;

        /// <param name="open">Called when the player taps the money.</param>
        public ResourceBar(VisualElement root, GameSession session, GameArt art, System.Action open)
        {
            this.session = session;
            var parent = root.Q("resources");
            budget = root.Q("budget");
            hint = root.Q<Label>("budgetHint");
            string[] names = { "Şehirler", "Ticaret", "Asker bakımı", "Kalan" };
            for (int i = 0; i < sums.Length; i++)
            {
                var row = UiParts.Box(root.Q("budgetRows"), "budget-row");
                row.EnableInClassList("budget-row--sum", i == 3);
                UiParts.Text(row, names[i], "budget-name");
                sums[i] = UiParts.Text(row, "", "budget-value");
                sums[i].EnableInClassList("budget-value--cost", i == 2);
            }
            for (int i = 0; i < Balance.ResourceCount; i++)
            {
                VisualElement box;
                if (i == (int)Resource.Money)
                {
                    parent.Add(box = new Button(open) { name = "moneyButton" });
                    box.AddToClassList("resource");
                    box.AddToClassList("resource--button");
                }
                else box = UiParts.Box(parent, "resource");
                UiParts.Picture(box, art.Of((Resource)i), "resource-icon");
                var texts = UiParts.Box(box, "resource-texts");
                amounts[i] = UiParts.Text(texts, "", "resource-amount");
                incomes[i] = UiParts.Text(texts, "", "resource-income");
            }
        }

        public void Refresh()
        {
            for (int i = 0; i < Balance.ResourceCount; i++)
            {
                amounts[i].text = GameText.Short(session.World.StockOf(session.Player, (Resource)i));
                double more = session.World.IncomeOf(session.Player, (Resource)i);
                incomes[i].text = (more < -.5 ? "−" : "+") + GameText.Number(System.Math.Abs(more));
            }
            var w = session.World;
            double net = w.IncomeOf(session.Player, Resource.Money), upkeep = w.UpkeepOf(session.Player);
            incomes[(int)Resource.Money].EnableInClassList("resource-income--none", net < 1);
            incomes[(int)Resource.Oil].EnableInClassList("resource-income--none", w.IncomeOf(session.Player, Resource.Oil) < -.5);
            if (budget.style.display == DisplayStyle.None) return;
            double trade = w.TradeIncomeOf(session.Player);
            sums[0].text = "+" + GameText.Number(net + upkeep - trade);
            sums[1].text = "+" + GameText.Number(trade);
            UiParts.Show(sums[1].parent, w.CountTrades(session.Player) > 0);
            sums[2].text = "−" + GameText.Number(upkeep);
            sums[3].text = "+" + GameText.Number(net);
            sums[3].EnableInClassList("budget-value--cost", net < 1);
            hint.text = (!w.ArmiesAreLimited ? "" : $"Ordu {w.ArmySizeOf(session.Player)}/{w.ArmyLimitOf(session.Player)}: şehir ve sanayi kurdukça sınır büyür, uçak ve gemi sayılmaz.\n")
                + $"{w.TroopsOf(session.Player)} birlik. Birlik başı {w.UpkeepOf(session.Player, Unit.Infantry):0}, savaş gemisi {w.UpkeepOf(session.Player, Unit.Warship):0}."
                + $"\nYoldakiler şu an saatte {GameText.Number(w.FuelOf(session.Player))} petrol yakıyor. Tank {Balance.FuelOf(Unit.Tank):0}, uçak {Balance.FuelOf(Unit.Plane):0}, savaş gemisi {Balance.FuelOf(Unit.Warship):0}.";
        }
    }
}
