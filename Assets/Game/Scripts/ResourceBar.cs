using Game.Rules;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The four stocks of the player and their hourly income.</summary>
    public class ResourceBar
    {
        readonly GameSession session;
        readonly Label[] amounts = new Label[Balance.ResourceCount], incomes = new Label[Balance.ResourceCount];

        public ResourceBar(VisualElement parent, GameSession session, GameArt art)
        {
            this.session = session;
            for (int i = 0; i < Balance.ResourceCount; i++)
            {
                var box = UiParts.Box(parent, "resource");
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
                amounts[i].text = GameText.Number(session.World.StockOf(session.Player, (Resource)i));
                incomes[i].text = "+" + GameText.Number(session.World.IncomeOf(session.Player, (Resource)i));
            }
        }
    }
}
