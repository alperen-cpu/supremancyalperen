using System;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Card for sending planes: how many leave the chosen base for the next army the player taps.</summary>
    public class AirPanel
    {
        readonly GameSession session;
        readonly MapData data;
        readonly VisualElement card, rearm;
        readonly Label title, count, rearmTime;
        int known;

        /// <summary>The base, or -1 while the card is closed.</summary>
        public int Base { get; private set; } = -1;
        public int Count { get; private set; }

        public AirPanel(VisualElement root, GameSession session, MapData data, GameArt art, Action close)
        {
            this.session = session;
            this.data = data;
            card = root.Q("airCard");
            title = root.Q<Label>("airTitle");
            root.Q<Button>("airClose").clicked += close;
            var tile = UiParts.Box(root.Q("airUnits"), "army-tile");
            UiParts.Picture(tile, art.Of(Unit.Plane), "army-picture");
            var side = UiParts.Box(tile, "army-side");
            count = UiParts.Text(side, "", "army-count");
            var buttons = UiParts.Box(side, "army-buttons");
            Step(buttons, "−", -1);
            Step(buttons, "+", 1);
            rearm = root.Q("airRearm");
            UiParts.Picture(rearm, art.Of(Icon.Hammer), "order-icon");
            UiParts.Text(rearm, "Hazırlanıyor", "road-time");
            rearmTime = UiParts.Text(rearm, "", "order-time");
        }

        void Step(VisualElement parent, string text, int by)
        {
            var button = new Button(() =>
            {
                Count = Mathf.Clamp(Count + by, 1, Mathf.Max(1, known));
                Refresh();
            }) { text = text };
            button.AddToClassList("step");
            parent.Add(button);
        }

        public void Select(int province)
        {
            Base = province;
            card.EnableInClassList("card--open", province >= 0);
            known = -1;
            Refresh();
        }

        public void Refresh()
        {
            if (Base < 0) return;
            var w = session.World;
            int ready = w.PlanesReady(Base);
            if (ready != known) Count = known = ready;
            title.text = data.provinces[Base].name;
            count.text = Count < ready ? $"{Count} / {ready}" : ready.ToString();
            double left = w.RearmLeft(Base);
            UiParts.Show(rearm, left > 0);
            rearmTime.text = GameText.Duration(left);
        }
    }
}
