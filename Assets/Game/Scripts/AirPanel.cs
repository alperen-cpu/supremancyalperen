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
        readonly VisualElement card, rearm, buttons;
        readonly Button recall;
        readonly Label title, side, hint, count, rearmText, rearmTime;
        int known;

        /// <summary>The base, or -1 while the card is closed.</summary>
        public int Base { get; private set; } = -1;
        public int Count { get; private set; }
        /// <summary>Planes in the air whose card is open, or null.</summary>
        public Flight Flying { get; private set; }
        public bool Open => Base >= 0 || Flying != null;
        /// <summary>Another card lies in its place for a while.</summary>
        public bool Covered { set => card.EnableInClassList("card--open", Open && !value); }
        /// <summary>The base at which the planes on the card have just landed, or -1.</summary>
        public int Landed => Flying is { Alive: true, Phase: FlightPhase.Rearming } f && session.World.OwnerOf(f.Base) == session.Player ? f.Base : -1;

        public AirPanel(VisualElement root, GameSession session, MapData data, GameArt art, Action close, Action<Flight> callBack)
        {
            this.session = session;
            this.data = data;
            card = root.Q("airCard");
            title = root.Q<Label>("airTitle");
            side = root.Q<Label>("airSide");
            hint = root.Q<Label>("airHint");
            root.Q<Button>("airClose").clicked += close;
            recall = root.Q<Button>("airRecall");
            recall.clicked += () => callBack(Flying);
            recall.Insert(0, new BackIcon());
            var tile = UiParts.Box(root.Q("airUnits"), "army-tile");
            UiParts.Picture(tile, art.Of(Unit.Plane), "army-picture");
            var texts = UiParts.Box(tile, "army-side");
            count = UiParts.Text(texts, "", "army-count");
            buttons = UiParts.Box(texts, "army-buttons");
            Step(buttons, "−", -1);
            Step(buttons, "+", 1);
            rearm = root.Q("airRearm");
            UiParts.Picture(rearm, art.Of(Icon.Hammer), "order-icon");
            rearmText = UiParts.Text(rearm, "", "road-time");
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
            Flying = null;
            card.EnableInClassList("card--open", province >= 0);
            known = -1;
            Refresh();
        }

        /// <summary>Shows planes in the air.</summary>
        public void Select(Flight flight)
        {
            Base = -1;
            Flying = flight;
            card.EnableInClassList("card--open", flight != null);
            Refresh();
        }

        void RefreshFlight()
        {
            var f = Flying;
            if (!f.Alive)
            {
                Select(null);
                return;
            }
            var home = data.provinces[f.Base];
            bool striking = f.Phase == FlightPhase.Out;
            title.text = home.name;
            side.text = striking ? "Hedefe uçuyor" : f.Target == null ? "Yeni üssüne uçuyor" : "Üssüne dönüyor";
            count.text = f.Count.ToString();
            UiParts.Show(buttons, false);
            UiParts.Show(recall, session.World.MayRecall(f));
            UiParts.Show(rearm, true);
            rearmText.text = striking ? "Vuruşa kalan" : "İnişe kalan";
            double way = Vector2.Distance(new Vector2(home.x, home.y), new Vector2((float)f.X, (float)f.Y) / 100) * GameSession.KilometresPerUnit;
            rearmTime.text = GameText.Duration((1 - session.World.ProgressOf(f)) * way / Balance.Speed(Unit.Plane) * World.Hour);
            hint.text = striking && f.Target != null ? $"Hedef: {data.countries[f.Target.Owner].name} ordusu" : "İnince yeniden emir verebilirsin";
        }

        public void Refresh()
        {
            if (Flying != null) RefreshFlight();
            if (Base < 0) return;
            var w = session.World;
            side.text = "Hava üssü";
            hint.text = "Vurmak için düşman orduya, taşımak için halkalı üssüne dokun";
            rearmText.text = "Hazırlanıyor";
            UiParts.Show(buttons, true);
            UiParts.Show(recall, false);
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
