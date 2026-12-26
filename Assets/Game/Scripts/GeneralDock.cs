using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The player's generals at the left of the screen. One is given to an army by dragging the portrait onto it.</summary>
    public class GeneralDock
    {
        const float K = FacePaint.K, Radius = 42 * K, MoreRadius = 20 * K, MoreAside = 18 * K;
        /// <summary>Points a finger may move before a tap becomes a drag, and seconds the card of a general stays open.</summary>
        const float DragFrom = 14, CardSeconds = 6;

        class Slot
        {
            public VisualElement box, time;
            public GeneralFace face;
            public DockMark under, over;
            public Label day, left;
            public General general;
            public double round;
            public float struck = -9, angrySince, spaced;
        }

        readonly VisualElement root, dock, card, hint, fill;
        readonly GameSession session;
        readonly MapView map;
        readonly MapCamera camera;
        readonly GameAudio sound;
        readonly OrderBox box;
        readonly GeneralFace ghost;
        readonly Label cardName, cardValue, cardWhat, cardKills;
        readonly Slot[] slots = new Slot[Balance.GeneralSlots];

        Slot pressed, open;
        bool dragging;
        Vector2 pressedAt, finger;
        float dragSince, cardUntil;
        Army goal;

        /// <summary>A general still on the way here from the card; the place stays empty until then.</summary>
        public Func<General, bool> Arriving = _ => false;
        /// <summary>An army has got a general.</summary>
        public Action Assigned;

        /// <summary>Armies a general may be given to besides what the rules say.</summary>
        public Func<Army, bool> May = _ => true;
        /// <summary>News stand where the hint would be.</summary>
        public bool Crowded { private get; set; }

        public bool Dragging => dragging;
        public bool Pressed => pressed != null;
        World World => session.World;

        public GeneralDock(VisualElement root, GameSession session, MapView map, MapCamera camera, GameArt art, GameAudio sound, OrderBox box)
        {
            (this.root, this.session, this.map, this.camera, this.sound, this.box) = (root, session, map, camera, sound, box);
            dock = root.Q("dock");
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i] = new Slot { box = UiParts.Box(dock, "dock-slot") };
                slot.box.pickingMode = PickingMode.Position;
                slot.box.Add(slot.under = new DockMark());
                slot.box.Add(slot.face = new GeneralFace(art));
                slot.face.AddToClassList("dock-fill");
                slot.box.Add(slot.over = new DockMark());
                slot.day = UiParts.Text(slot.box, "", "dock-day");
                slot.time = UiParts.Box(slot.box, "dock-time");
                slot.time.Add(new ClockIcon());
                slot.left = UiParts.Text(slot.time, "", "aim-time");
                slot.box.RegisterCallback<PointerDownEvent>(e => Press(slot, e));
                slot.box.RegisterCallback<PointerMoveEvent>(Move);
                slot.box.RegisterCallback<PointerUpEvent>(e => Release(e));
                slot.box.RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
            }
            hint = UiParts.Box(dock, "dock-hint");
            UiParts.Text(hint, "Orduya sürükle", "dock-hint-text");
            card = UiParts.Box(dock, "dock-card");
            cardName = UiParts.Text(card, "", "dock-name");
            var row = UiParts.Box(card, "dock-row");
            cardValue = UiParts.Text(row, "", "dock-value");
            cardWhat = UiParts.Text(row, "", "dock-what");
            row = UiParts.Box(card, "dock-row");
            row.Add(new StarIcon());
            fill = UiParts.Box(UiParts.Box(row, "dock-bar"), "dock-bar-fill");
            cardKills = UiParts.Text(row, "", "dock-kills");
            ghost = new GeneralFace(art) { StarSize = 9 * K };
            ghost.AddToClassList("dock-ghost");
            root.Insert(root.IndexOf(root.Q("menu")), ghost);
            UiParts.Show(ghost, false);
            CloseCard();
        }

        /// <summary>The middle of a place in the dock, in the space of the root.</summary>
        public Vector2 PlaceOf(int slot) => root.WorldToLocal(slots[slot].box.worldBound.center);
        public const float PlaceRadius = Radius;

        // ---- The finger ----

        void Press(Slot slot, PointerDownEvent e)
        {
            if (slot.general == null || pressed != null) return;
            pressed = slot;
            pressedAt = finger = e.position;
            slot.box.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void Move(PointerMoveEvent e)
        {
            if (pressed == null) return;
            finger = e.position;
            if (dragging || Vector2.Distance(finger, pressedAt) < DragFrom || World.Winner >= 0) return;
            if (World.StateOf(pressed.general) == GeneralState.Wounded) return;
            dragging = true;
            dragSince = Time.unscaledTime;
            CloseCard();
            sound.PlayPanel();
        }

        void Release(PointerUpEvent e)
        {
            if (pressed == null) return;
            finger = e.position;
            var (slot, drop) = (pressed, dragging);
            if (drop) Aim();
            var army = goal;
            Cancel();
            slot.box.ReleasePointer(e.pointerId);
            if (!drop) Toggle(slot);
            else if (army != null && session.Order(Command.Assign(session.Player, slot.general, army)) == CommandResult.Ok)
            {
                sound.PlayOrder();
                map.Pop(army);
                Assigned?.Invoke();
            }
        }

        public void Cancel()
        {
            if (dragging)
            {
                box.Hide();
                map.Marked = null;
                UiParts.Show(ghost, false);
            }
            pressed = null;
            dragging = false;
            goal = null;
        }

        /// <summary>Looks for the army the finger means and says so.</summary>
        void Aim()
        {
            var screen = new Vector2(finger.x / root.layout.width * Screen.width, Screen.height - finger.y / root.layout.height * Screen.height);
            camera.Drift(screen, dragSince);
            var at = camera.PointAt(screen);
            var g = pressed.general;
            goal = map.ArmyNear(at, a => May(a) && World.CanAssign(session.Player, g, a) == CommandResult.Ok);
            map.Marked = goal;
            ghost.Set(g.Kind, map.Moods.Of(g), 46 * K, g.Rank);
            ghost.style.left = finger.x;
            ghost.style.top = finger.y - 34 * K;
            UiParts.Show(ghost, true);
            string word = null;
            if (goal != null) word = World.StateOf(g) == GeneralState.Free ? null : $"{Balance.TransferHours:0} saatte geçer";
            else if (map.ArmyAt(at) is { } other && other.Owner == session.Player) word = Reason(g, other);
            if (word == null) box.Hide();
            else
            {
                box.Say(word);
                box.Place(screen + new Vector2(0, 60f / root.layout.height * Screen.height));
            }
        }

        string Reason(General g, Army a)
        {
            if (a.IsFleet) return "Gemiye verilmez";
            if (g.Army == a) return null;
            if (g.Army?.Battle != null) return "Savaşı bırakamaz";
            if (a.General != null) return "Generali var";
            return a.Battle != null ? "Ordu savaşta" : a.OnRoad ? "Ordu yolda" : World.OwnerOf(a.From) != session.Player ? "Kendi toprağında verilir" : null;
        }

        // ---- What it shows ----

        void Toggle(Slot slot)
        {
            if (open == slot) { CloseCard(); return; }
            sound.PlayPanel();
            open = slot;
            cardUntil = Time.unscaledTime + CardSeconds;
            UiParts.Show(card, true);
        }

        public void CloseCard()
        {
            open = null;
            UiParts.Show(card, false);
        }

        public void Tick()
        {
            var own = World.GeneralsOf(session.Player);
            if (dragging && (!own.Contains(pressed.general) || World.StateOf(pressed.general) == GeneralState.Wounded)) Cancel();
            if (dragging) Aim();
            int free = -1;
            float above = -99;
            for (int i = 0; i < slots.Length; i++)
            {
                var g = i < own.Count && !Arriving(own[i]) ? own[i] : null;
                Show(slots[i], g, i);
                Space(slots[i], g, ref above);
                if (g != null && free < 0 && World.StateOf(g) == GeneralState.Free) free = i;
            }
            // Until the first one has an army nobody can know what the portraits are for.
            bool help = free >= 0 && !dragging && open == null && own.TrueForAll(g => World.StateOf(g) == GeneralState.Free && g.Kills == 0);
            help &= !Crowded;
            UiParts.Show(hint, help);
            if (help) hint.style.top = slots[free].box.layout.center.y - 26 + 2 * Mathf.Sin(Time.unscaledTime * 3);
            if (open != null && (open.general == null || Time.unscaledTime > cardUntil)) CloseCard();
            if (open != null) FillCard(open.general);
        }

        /// <summary>Moves a place down as far as the portraits have grown, so that nobody covers the stars of the one above.</summary>
        /// <param name="above">How far the last one reaches below its middle.</param>
        void Space(Slot slot, General g, ref float above)
        {
            const float gap = 29, high = 118;
            float grown = Radius + (g != null ? MoreRadius * map.Moods.Of(g).Stir : 0);
            bool waits = g != null && World.StateOf(g) is GeneralState.Wounded or GeneralState.Travelling;
            float more = Mathf.Max(0, above + grown + (waits ? 26 * K : 0) + 5 - high - gap);
            if (slot.spaced != more) slot.box.style.marginTop = 14 + (slot.spaced = more);
            above = grown + 13 * K;
        }

        void Show(Slot slot, General g, int index)
        {
            slot.general = g;
            var state = g != null ? World.StateOf(g) : GeneralState.Free;
            bool waits = state == GeneralState.Wounded || state == GeneralState.Travelling, away = dragging && pressed == slot;
            UiParts.Show(slot.day, g == null && index >= World.GeneralSlots);
            UiParts.Show(slot.time, waits);
            slot.under.Set(g == null, 0, false, Radius);
            if (g == null)
            {
                slot.face.Set(default, default, 0, -1);
                slot.over.Set(false, 0, false, Radius);
                slot.day.text = session.DayText(Balance.GeneralDay(index) * World.Day);
                return;
            }
            var look = map.Moods.Of(g);
            float stir = look.Stir, radius = Radius + MoreRadius * stir;
            slot.face.Set(g.Kind, look, radius, g.Rank, state == GeneralState.Wounded);
            slot.face.style.opacity = away ? .35f : state == GeneralState.Travelling ? .6f : 1;
            slot.face.style.translate = new Translate(MoreAside * stir + Tremble(slot, g, look), 0);
            slot.over.Set(false, waits ? 1 - (float)(World.WaitOf(g) / World.Hour / (state == GeneralState.Wounded ? Balance.WoundHours : Balance.TransferHours)) : 0, state == GeneralState.Leading && !away, radius);
            slot.over.style.translate = new Translate(MoreAside * stir, 0);
            if (!waits) return;
            slot.time.style.top = slot.box.layout.height / 2 - radius - 26 * K;
            slot.time.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            slot.time.style.marginLeft = MoreAside * stir;
            double hours = Math.Ceiling(World.WaitOf(g) / World.Hour);
            string left = hours > 1 ? $"{hours:0} sa" : GameText.Duration(World.WaitOf(g));
            if (slot.left.text != left) slot.left.text = left;
        }

        /// <summary>The portrait shakes when a battle begins and with every exchange of fire, not all the hours in between.</summary>
        static float Tremble(Slot slot, General g, Look look)
        {
            float now = Time.unscaledTime;
            if (look.To != Mood.Angry || g.Army?.Battle == null)
            {
                slot.angrySince = now;
                slot.round = 0;
                return 0;
            }
            if (slot.round != g.Army.Battle.NextRound)
            {
                slot.round = g.Army.Battle.NextRound;
                slot.struck = now;
            }
            float strength = Mathf.Max(1 - (now - slot.angrySince) / 6, 1 - (now - slot.struck) / 1.5f);
            return strength > 0 ? Mathf.Sin(now * 46) * 1.3f * K * Mathf.Min(1, strength * 2) : 0;
        }

        void FillCard(General g)
        {
            card.style.top = open.box.layout.center.y - card.layout.height / 2;
            cardName.text = GeneralText.Name(g.Kind) + " · " + GeneralText.RankName(g.Rank);
            (cardValue.text, cardWhat.text) = GeneralText.Effect(g.Kind, g.Rank);
            int kills = (int)(g.Kills + 1e-6), next = g.Rank < Balance.MostRank ? Balance.StarsAt(g.Rank + 1) : 0;
            UiParts.Show(cardKills.parent, next > 0);
            if (next == 0) return;
            cardKills.text = $"{kills}/{next}";
            fill.style.width = Length.Percent(100f * kills / next);
        }
    }

    /// <summary>What is drawn around a portrait in the dock: the empty place below it, or the clock and the tick above it.</summary>
    public class DockMark : VisualElement
    {
        const float K = FacePaint.K;
        bool empty, tick;
        float done, radius;

        public DockMark()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("dock-fill");
            generateVisualContent += Draw;
        }

        public void Set(bool empty, float done, bool tick, float radius)
        {
            // The ring moves a hair every picture; only draw it anew when that can be seen.
            done = Mathf.Ceil(done * 360) / 360;
            if (this.empty == empty && this.done == done && this.tick == tick && this.radius == radius) return;
            (this.empty, this.done, this.tick, this.radius) = (empty, done, tick, radius);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var at = contentRect.center;
            if (empty)
            {
                FacePaint.Disc(p, at, radius, new Color(.078f, .094f, .102f, .78f));
                p.strokeColor = new Color(.475f, .5f, .498f);
                p.lineWidth = 2.5f * K;
                for (int i = 0; i < 16; i++)
                {
                    p.BeginPath();
                    p.Arc(at, radius, i * 22.5f, i * 22.5f + 12.7f);
                    p.Stroke();
                }
            }
            if (done > 0)
            {
                p.strokeColor = new Color(.933f, .769f, .408f);
                p.lineWidth = 6 * K;
                p.BeginPath();
                p.Arc(at, radius + 3 * K, -90, -90 + 360 * Mathf.Min(done, .9999f));
                p.Stroke();
            }
            if (!tick) return;
            float q = radius / (42 * K);
            var mark = at + new Vector2(32, -30) * (K * q);
            FacePaint.Disc(p, mark, 15 * K, GeneralText.Own);
            FacePaint.Disc(p, mark, 12.5f * K, new Color(.2f, .25f, .12f));
            p.strokeColor = Color.white;
            p.lineWidth = 3.5f * K;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(mark + new Vector2(-6, 0) * K);
            p.LineTo(mark + new Vector2(-1, 5) * K);
            p.LineTo(mark + new Vector2(7, -5) * K);
            p.Stroke();
        }
    }

    /// <summary>One golden star.</summary>
    public class StarIcon : VisualElement
    {
        public StarIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("star-icon");
            generateVisualContent += context => FacePaint.Star(context.painter2D, contentRect.center, contentRect.width * .42f);
        }
    }
}
