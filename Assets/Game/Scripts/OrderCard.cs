using System;
using Game.Rules;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Asks before a tapped order is given: who goes where, how it would end, and whether the tapped city was meant instead.</summary>
    public class OrderCard
    {
        static readonly Unit[] Kinds = { Unit.Infantry, Unit.Tank, Unit.Artillery, Unit.AirDefence, Unit.Plane, Unit.Warship };

        readonly Label from, to;
        readonly Label[] counts = new Label[Balance.UnitCount];
        readonly Button open, army, works;
        readonly VisualElement goals, armyIcon, worksIcon;
        readonly Label armyText, worksText;
        readonly GameArt art;

        public VisualElement Box { get; }
        /// <summary>The verdict on the order, inside the card.</summary>
        public OrderBox Verdict { get; }

        /// <param name="aim">The player wants to hit the works (true) or the army of the city.</param>
        public OrderCard(VisualElement root, GameArt art, Action give, Action look, Action cancel, Action<bool> aim)
        {
            this.art = art;
            Box = new VisualElement { name = "orderCard" };
            Box.AddToClassList("card");
            Box.AddToClassList("order-card");
            var after = root.Q("airCard");
            after.parent.Insert(after.parent.IndexOf(after) + 1, Box);

            var head = UiParts.Box(Box, "order-head");
            from = UiParts.Text(head, "", "order-place");
            head.Add(new GoIcon());
            to = UiParts.Text(head, "", "order-place");

            goals = UiParts.Box(Box, "goals");
            goals.pickingMode = PickingMode.Position;
            (army, armyIcon, armyText) = Goal("goalArmy", () => aim(false));
            (works, worksIcon, worksText) = Goal("goalWorks", () => aim(true));

            var middle = UiParts.Box(Box, "order-middle");
            var units = UiParts.Box(middle, "order-units");
            foreach (var u in Kinds)
            {
                var pair = UiParts.Box(units, "cost");
                UiParts.Picture(pair, art.Of(u), "order-unit");
                counts[(int)u] = UiParts.Text(pair, "", "order-count");
            }
            Verdict = new OrderBox(root, art, middle);

            var row = UiParts.Box(Box, "order-buttons");
            Push(row, "orderGive", "GÖNDER", "order-button--give", give);
            open = Push(row, "orderOpen", "", "order-button--open", look);
            Push(row, "orderCancel", "Vazgeç", "order-button--cancel", cancel);
        }

        (Button, VisualElement, Label) Goal(string name, Action act)
        {
            var b = new Button(act) { name = name };
            b.AddToClassList("goal");
            goals.Add(b);
            return (b, UiParts.Box(b, "goal-icon"), UiParts.Text(b, "", "goal-text"));
        }

        /// <summary>Lets the player choose between an army and the refinery or steelworks behind it; null for no choice.</summary>
        public void Choose(Army foe, Resource gives, bool wantsWorks)
        {
            UiParts.Show(goals, foe != null);
            if (foe == null) return;
            var most = Unit.Infantry;
            foreach (var u in Kinds) if (foe.CountOf(u) > foe.CountOf(most)) most = u;
            UiParts.SetPicture(armyIcon, art.Of(most));
            armyText.text = $"Ordu {foe.Size}";
            UiParts.SetPicture(worksIcon, art.Of(gives));
            worksText.text = GameText.Works(gives);
            army.EnableInClassList("goal--on", !wantsWorks);
            works.EnableInClassList("goal--on", wantsWorks);
        }

        static Button Push(VisualElement row, string name, string text, string style, Action act)
        {
            var b = new Button(act) { name = name, text = text };
            b.AddToClassList("order-button");
            b.AddToClassList(style);
            row.Add(b);
            return b;
        }

        /// <param name="city">The city that can be opened instead, or null.</param>
        public void Show(string start, string goal, Func<Unit, int> units, string city)
        {
            from.text = start;
            to.text = goal;
            foreach (var u in Kinds)
            {
                int n = units(u);
                UiParts.Show(counts[(int)u].parent, n > 0);
                counts[(int)u].text = n.ToString();
            }
            UiParts.Show(open, city != null);
            if (city != null)
            {
                open.text = GameText.Object(city) + " aç";
                open.EnableInClassList("order-button--long", open.text.Length > 15);
            }
            Box.AddToClassList("card--open");
        }

        public void Hide() => Box.RemoveFromClassList("card--open");
    }
}
