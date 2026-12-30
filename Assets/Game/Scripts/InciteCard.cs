using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>On the card of an enemy's city: how angry its people are, when they rise, and the button that sends an agent to stir them up.</summary>
    public class InciteCard
    {
        const string Face = "isyan-yuz";

        readonly GameSession session;
        readonly MapData data;
        readonly VisualElement box, actions, price, go;
        readonly UnrestRing ring;
        readonly UnrestBar bar;
        readonly Label guard, now, then, word;
        readonly Button send;
        int province = -1;

        World World => session.World;

        public InciteCard(VisualElement card, GameSession session, MapData data, GameArt art, System.Action<CommandResult> told)
        {
            (this.session, this.data) = (session, data);
            actions = card.Q(className: "actions");
            box = UiParts.Box(null, "incite");
            card.Insert(card.IndexOf(actions), box);
            box.Add(ring = new UnrestRing(art.City("isyan-cerceve"), art.City(Face)));
            var side = UiParts.Box(box, "incite-side");
            var row = UiParts.Box(side, "incite-row");
            UiParts.Text(row, "Halkın öfkesi", "incite-name");
            guard = UiParts.Text(row, "", "incite-guard");
            side.Add(bar = new UnrestBar());
            row = UiParts.Box(side, "incite-row");
            UiParts.Text(row, "İsyana", "incite-name");
            var times = UiParts.Box(row, "incite-times");
            now = UiParts.Text(times, "", "incite-now");
            times.Add(go = new GoIcon());
            then = UiParts.Text(times, "", "incite-then");

            send = new Button(() => told(session.Order(Command.Incite(session.Player, province)))) { name = "inciteButton" };
            send.AddToClassList("action");
            send.AddToClassList("incite-send");
            word = UiParts.Text(send, "", "incite-word");
            price = UiParts.Box(send, "incite-price");
            UiParts.Picture(price, art.Of(Rules.Resource.Money), "incite-money");
            UiParts.Text(price, GameText.Number(Balance.Agent.Of(Rules.Resource.Money)), "incite-cost");
            actions.Add(send);
        }

        public void Show(int province)
        {
            this.province = province;
            var w = World;
            bool open = province >= 0 && w.AtWar(session.Player, w.OwnerOf(province)) && !w.InRevolt(province) && w.PressureOf(province) > 0;
            UiParts.Show(box, open);
            UiParts.Show(send, open);
            actions.EnableInClassList("actions--tall", open);
            if (!open) return;

            var can = w.Try(Command.Incite(session.Player, province));
            int by = w.InciterOf(province);
            // What would become of it is shown as long as nothing but money or another agent is in the way.
            bool offer = can is CommandResult.Ok or CommandResult.TooExpensive or CommandResult.Busy, stirred = offer || by >= 0;
            float anger = (float)w.UnrestOf(province), after = stirred ? (float)w.UnrestAfter(province, offer) : anger;
            ring.Set(anger, after);
            bar.Set(anger, after);
            guard.text = $"{w.GarrisonOf(province)} asker koruyor";
            double left = w.RevoltLeft(province);
            now.text = left < 0 ? "Halk sakinleşiyor" : Hours(left);
            now.EnableInClassList("incite-now--calm", left < 0);
            UiParts.Show(go, offer);
            UiParts.Show(then, offer);
            if (offer) then.text = Hours(w.RevoltLeft(province, true));

            word.text = can switch
            {
                CommandResult.Ok => "KIŞKIRT",
                CommandResult.TooExpensive => "Para yetmiyor",
                CommandResult.Busy => $"Ajanın {GameText.In(data.provinces[w.AgentOf(session.Player)].name)}",
                CommandResult.Resting => $"{Hours(w.InciteRest(province))} sonra",
                CommandResult.Guarded => "Şehir korunuyor",
                CommandResult.AlreadySo => (by == session.Player ? "Ajan sahada · " : "Başka ajan var · ") + Hours(w.InciteLeft(province)),
                _ => "Şu an olmaz"
            };
            UiParts.Show(price, can is CommandResult.Ok or CommandResult.TooExpensive);
            send.SetEnabled(can == CommandResult.Ok);
            send.EnableInClassList("incite-send--on", can == CommandResult.Ok);
        }

        static string Hours(double seconds) => Mathf.CeilToInt((float)(seconds / World.Hour) - .001f) + " sa";
    }

    /// <summary>The rebel in the ring as on the map: what has gathered in gold, what the agent adds in red.</summary>
    public class UnrestRing : VisualElement
    {
        const int Steps = 24;
        /// <summary>The groove of Tools/Art/revoltpack.py as a share of half the picture, and how far above its middle the ring lies.</summary>
        const float From = .764f, To = .855f, Up = .023f, Gap = .1f;
        static readonly Color Gold = new(1, .8f, .2f), Red = new(1, .23f, .15f);

        readonly VisualElement pieces;
        int now = -1, then;

        public UnrestRing(Sprite frame, Sprite face)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("unrest-ring");
            UiParts.Picture(this, frame, "unrest-whole");
            pieces = UiParts.Box(this, "unrest-whole");
            pieces.generateVisualContent += Draw;
            UiParts.Picture(this, face, "unrest-face");
        }

        public void Set(float anger, float after)
        {
            int a = Mathf.Clamp(Mathf.RoundToInt(anger * Steps), 0, Steps), b = Mathf.Clamp(Mathf.RoundToInt(after * Steps), a, Steps);
            if ((a, b) == (now, then)) return;
            (now, then) = (a, b);
            pieces.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            float half = pieces.contentRect.width / 2;
            var c = pieces.contentRect.center - new Vector2(0, Up * half);
            for (int i = 0; i < then; i++)
            {
                Vector2 At(float turn, float far)
                {
                    float a = 2 * Mathf.PI * turn / Steps;
                    return c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (far * half);
                }
                p.fillColor = i < now ? Gold : Red;
                p.BeginPath();
                p.MoveTo(At(i + Gap, From));
                p.LineTo(At(i + 1 - Gap, From));
                p.LineTo(At(i + 1 - Gap, To));
                p.LineTo(At(i + Gap, To));
                p.ClosePath();
                p.Fill();
            }
        }
    }

    /// <summary>The same as a bar; what is to come is striped.</summary>
    public class UnrestBar : VisualElement
    {
        readonly VisualElement gold, red;

        public UnrestBar()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("unrest-bar");
            red = UiParts.Box(this, "unrest-red");
            red.generateVisualContent += Draw;
            gold = UiParts.Box(this, "unrest-gold");
        }

        public void Set(float anger, float after)
        {
            gold.style.width = Length.Percent(anger * 100);
            red.style.width = Length.Percent(after * 100);
        }

        void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var box = red.contentRect;
            float wide = box.height * .55f;
            p.fillColor = new Color(1, .29f, .2f);
            for (float x = 0; x < box.width; x += 2 * wide)
            {
                // Slanted, and cut off at the end.
                float a = Mathf.Min(x + wide, box.width), b = Mathf.Min(x + 2 * wide, box.width), c = Mathf.Min(x + wide * .9f, box.width);
                p.BeginPath();
                p.MoveTo(new Vector2(a, 0));
                p.LineTo(new Vector2(b, 0));
                p.LineTo(new Vector2(c, box.height));
                p.LineTo(new Vector2(x, box.height));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
