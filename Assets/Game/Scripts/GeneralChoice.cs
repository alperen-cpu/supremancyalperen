using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>"Generalini seç": three cards, one of which joins the player and flies to the dock.</summary>
    public class GeneralChoice
    {
        const float K = FacePaint.K, FadeAt = .55f, GoneAt = .9f, FlySeconds = .6f, LookEvery = .3f;
        /// <summary>How long it waits for the server.</summary>
        const float PatienceSeconds = 6;

        class Card
        {
            public GeneralKind kind;
            public VisualElement root;
            public GeneralPicture picture;
        }

        readonly VisualElement root, veil, row;
        readonly GameSession session;
        readonly GameArt art;
        readonly GameAudio sound;
        readonly GeneralFace flyer;
        readonly List<Card> cards = new();
        int chosen = -1;
        float chosenAt, nextLook;
        Vector2 start;
        bool flies;

        /// <summary>The middle of a place in the dock.</summary>
        public Func<int, Vector2> PlaceOf;

        public bool IsOpen { get; private set; }
        /// <summary>Where the cards are on the panel.</summary>
        public IEnumerable<Rect> Cards => cards.ConvertAll(c => c.root.worldBound);
        /// <summary>The general on the way to the dock.</summary>
        public General Coming { get; private set; }

        public GeneralChoice(VisualElement root, GameSession session, GameArt art, GameAudio sound)
        {
            (this.root, this.session, this.art, this.sound) = (root, session, art, sound);
            veil = UiParts.Box(null, "general-veil");
            veil.pickingMode = PickingMode.Position;
            UiParts.Text(veil, "Generalini seç", "general-title");
            row = UiParts.Box(veil, "general-row");
            root.Insert(root.IndexOf(root.Q("menu")), veil);
            flyer = new GeneralFace(art);
            flyer.AddToClassList("dock-ghost");
            root.Insert(root.IndexOf(root.Q("menu")), flyer);
            UiParts.Show(veil, false);
            UiParts.Show(flyer, false);
        }

        /// <param name="may">Whether nothing else is going on that the cards would cover.</param>
        public void Tick(bool may)
        {
            float now = Time.unscaledTime;
            if (chosen >= 0) Go(now - chosenAt);
            else if (IsOpen)
            {
                if (session.World.Winner >= 0 || session.World.HasFallen(session.Player)) Close();
            }
            else if (may && now >= nextLook)
            {
                nextLook = now + LookEvery;
                var kinds = session.World.CandidatesFor(session.Player);
                if (kinds.Count > 0) Open(kinds);
            }
        }

        void Open(List<GeneralKind> kinds)
        {
            IsOpen = true;
            row.Clear();
            cards.Clear();
            foreach (var kind in kinds)
            {
                int index = cards.Count;
                var card = new Card { kind = kind, root = UiParts.Box(row, "general-card"), picture = new GeneralPicture(art, kind) };
                card.root.pickingMode = PickingMode.Position;
                card.picture.AddToClassList("general-picture");
                card.root.Add(card.picture);
                var (value, what) = GeneralText.Effect(kind, 0);
                UiParts.Text(card.root, GeneralText.Name(kind), "general-name");
                card.root.Add(new StarIcon());
                UiParts.Text(card.root, value, "general-value");
                UiParts.Text(card.root, what, "general-what");
                card.root.RegisterCallback<ClickEvent>(_ => Choose(index));
                card.root.schedule.Execute(() => card.root.AddToClassList("general-card--in")).StartingIn(150 + 120 * index);
                cards.Add(card);
            }
            veil.RemoveFromClassList("general-veil--out");
            UiParts.Show(veil, true);
            sound.PlayPanel();
        }

        void Close()
        {
            IsOpen = false;
            UiParts.Show(veil, false);
        }

        void Choose(int index)
        {
            if (chosen >= 0 || session.Order(Command.Choose(session.Player, cards[index].kind)) != CommandResult.Ok) return;
            chosen = index;
            chosenAt = Time.unscaledTime;
            flies = false;
            Coming = Chosen();
            for (int i = 0; i < cards.Count; i++) cards[i].root.AddToClassList(i == index ? "general-card--on" : "general-card--off");
            sound.PlayOrder();
        }

        /// <summary>The general that has been chosen, once he is there.</summary>
        General Chosen() => session.World.GeneralsOf(session.Player).Find(g => g.Kind == cards[chosen].kind);

        void Go(float t)
        {
            var card = cards[chosen];
            card.picture.Set(new Look(Mood.Calm, Mood.Happy, Mathf.SmoothStep(0, 1, t / .28f)));
            if (t >= FadeAt) veil.AddToClassList("general-veil--out");
            if (t < GoneAt) return;
            if (Coming == null)
            {
                Coming = Chosen();
                if (Coming != null) chosenAt = Time.unscaledTime - GoneAt;
                else if (t > GoneAt + PatienceSeconds)
                {
                    Close();
                    chosen = -1;
                }
                return;
            }
            if (!flies)
            {
                flies = true;
                start = root.WorldToLocal(card.picture.worldBound.center);
                Close();
                UiParts.Show(flyer, true);
            }
            float k = Mathf.SmoothStep(0, 1, (t - GoneAt) / FlySeconds);
            var at = Vector2.Lerp(start, PlaceOf(session.World.GeneralsOf(session.Player).IndexOf(Coming)), k);
            flyer.Set(Coming.Kind, new Look(Mood.Happy), Mathf.Lerp(120 * K, GeneralDock.PlaceRadius, k), -1);
            flyer.style.left = at.x;
            flyer.style.top = at.y;
            if (k < 1) return;
            UiParts.Show(flyer, false);
            Coming = null;
            chosen = -1;
        }
    }
}
