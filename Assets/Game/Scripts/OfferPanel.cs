using Game.Rules;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>What other countries are asking the player, with a yes and a no.</summary>
    public class OfferPanel
    {
        readonly VisualElement box;
        readonly GameSession session;
        readonly GameArt art;

        public OfferPanel(VisualElement box, GameSession session, GameArt art)
        {
            this.box = box;
            this.session = session;
            this.art = art;
        }

        public void Refresh()
        {
            box.Clear();
            foreach (var offer in session.World.Offers)
            {
                if (offer.to != session.Player) continue;
                int from = offer.from;
                var row = UiParts.Box(box, "offer");
                UiParts.Picture(row, art.Flag(from), "log-flag");
                UiParts.Picture(row, art.Of(offer.wants == Relation.Peace ? Icon.Peace : Icon.Alliance), "log-icon");
                UiParts.Text(row, offer.wants == Relation.Peace ? "Barış istiyor" : "İttifak istiyor", "offer-text");
                Choice(row, "Kabul", "offer-yes", from, true);
                Choice(row, "Ret", "offer-no", from, false);
            }
        }

        void Choice(VisualElement row, string text, string style, int from, bool accept)
        {
            var button = new Button(() => session.Order(Command.Answer(session.Player, from, accept))) { text = text };
            button.AddToClassList("offer-button");
            button.AddToClassList(style);
            row.Add(button);
        }
    }
}
