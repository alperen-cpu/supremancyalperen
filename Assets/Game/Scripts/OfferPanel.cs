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
        readonly System.Action<CommandResult> told;

        public OfferPanel(VisualElement box, GameSession session, GameArt art, System.Action<CommandResult> told)
        {
            this.box = box;
            this.session = session;
            this.art = art;
            this.told = told;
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
                Choice(row, "Kabul", "offer-yes", Command.Answer(session.Player, from, true));
                Choice(row, "Ret", "offer-no", Command.Answer(session.Player, from, false));
            }
            foreach (var bid in session.World.Bids)
            {
                if (bid.to != session.Player) continue;
                var row = UiParts.Box(box, "offer");
                UiParts.Picture(row, art.Flag(bid.from), "log-flag");
                UiParts.Picture(row, art.Of(Icon.Money), "log-icon");
                UiParts.Text(row, session.World.PlanTrade(bid.from, bid.city, out var route) == CommandResult.Ok ? $"Ticaret istiyor, saatte +{GameText.Number(System.Math.Round(route.Gain))}" : "Ticaret istiyor", "offer-text");
                Choice(row, "Kabul", "offer-yes", Command.AnswerTrade(session.Player, bid.from, true));
                Choice(row, "Ret", "offer-no", Command.AnswerTrade(session.Player, bid.from, false));
            }
        }

        void Choice(VisualElement row, string text, string style, Command answer)
        {
            var button = new Button(() => { if (session.Order(answer) is var result && result != CommandResult.Ok) told(result); }) { text = text };
            button.AddToClassList("offer-button");
            button.AddToClassList(style);
            row.Add(button);
        }
    }
}
