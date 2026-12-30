using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>The small box beside the finger: how an order would end and how long it takes.</summary>
    public class OrderBox
    {
        readonly VisualElement root, box, row, flag, war, foeFlag, peace, time, help, warn, oil;
        readonly GeneralFace face;
        readonly Label title, units, left, foes, note, clock, aid, danger, fuel;
        readonly GameArt art;

        readonly bool docked;

        /// <param name="host">Where it lies fast, or null to stay beside the finger.</param>
        public OrderBox(VisualElement root, GameArt art, VisualElement host = null)
        {
            this.root = root;
            this.art = art;
            box = UiParts.Box(null, "aim");
            docked = host != null;
            box.EnableInClassList("aim--docked", docked);
            if (docked) host.Add(box); else root.Insert(root.IndexOf(root.Q("menu")), box);
            title = UiParts.Text(box, "", "aim-title");
            row = UiParts.Box(box, "aim-row");
            peace = UiParts.Picture(row, art.Of(Icon.Peace), "aim-icon");
            note = UiParts.Text(row, "", "aim-note");
            flag = UiParts.Box(row, "aim-flag");
            units = UiParts.Text(row, "", "aim-text");
            left = UiParts.Text(row, "", "aim-text");
            row.Add(war = new SwordIcon());
            foeFlag = UiParts.Box(row, "aim-flag");
            foes = UiParts.Text(row, "", "aim-text");
            time = UiParts.Box(box, "aim-row");
            time.Add(new ClockIcon());
            clock = UiParts.Text(time, "", "aim-time");
            oil = UiParts.Picture(time, art.Of(Resource.Oil), "aim-oil");
            fuel = UiParts.Text(time, "", "aim-fuel");
            warn = UiParts.Box(box, "aim-warn");
            danger = UiParts.Text(warn, "", "aim-danger");
            help = UiParts.Box(box, "aim-help");
            help.Add(face = new GeneralFace(art));
            face.AddToClassList("aim-face");
            aid = UiParts.Text(help, "", "aim-aid");
            Hide();
        }

        public void Hide() => UiParts.Show(box, false);

        /// <summary>Adds a line for the general who makes a difference.</summary>
        public void Aid(General g, Look look, string text)
        {
            UiParts.Show(help, true);
            face.Set(g.Kind, look, 14 * FacePaint.K, -1);
            aid.text = text;
        }

        /// <summary>Adds a line for enemies nearby who could be there first and turn the battle.</summary>
        public void Warn(int units, bool lost)
        {
            UiParts.Show(warn, true);
            danger.text = $"Yakında {units} düşman daha var, yetişirse {(lost ? "kaybedersin" : "riskli")}";
        }

        /// <summary>Adds the oil the way takes, or takes it away again.</summary>
        public void Burn(double amount, bool enough)
        {
            bool any = amount >= .5;
            UiParts.Show(oil, any);
            UiParts.Show(fuel, any);
            fuel.text = GameText.Number(amount);
            fuel.EnableInClassList("aim-fuel--short", !enough);
        }

        /// <summary>A raid on a refinery or steelworks: what it gives an hour now and afterwards.</summary>
        /// <param name="downed">Planes the known air defence would shoot down.</param>
        public void Tell(OrderLook look, string text, Resource gives, double before, double after, int downed, double seconds)
        {
            Fill(look, text, true, -1, GameText.Number(before) + " → ", GameText.Number(after), -1, "", null, seconds);
            UiParts.Show(flag, true);
            UiParts.SetPicture(flag, art.Of(gives));
            flag.AddToClassList("aim-flag--stock");
            if (downed <= 0) return;
            UiParts.Show(warn, true);
            danger.text = $"Hava savunması {downed} uçak düşürür";
        }

        /// <summary>One word, without a verdict.</summary>
        public void Say(string text) => Fill(OrderLook.None, text, false, -1, "", "", -1, "", null, -1);

        public void Peace() => Fill(OrderLook.None, "Barıştasınız", true, -1, "", "", -1, "", "Önce savaş ilan et", -1);

        /// <param name="country">Whose units are counted first.</param>
        /// <param name="after">What is left of them, in the colour of the verdict.</param>
        /// <param name="enemy">Country on the other side, or -1.</param>
        public void Tell(OrderLook look, string text, int country, string before, string after, int enemy, string against, double seconds) =>
            Fill(look, text, true, country, before, after, enemy, against, null, seconds);

        void Fill(OrderLook look, string text, bool more, int country, string before, string after, int enemy, string against, string remark, double seconds)
        {
            UiParts.Show(box, true);
            UiParts.Show(help, false);
            UiParts.Show(warn, false);
            Burn(0, true);
            box.EnableInClassList("aim--word", !more);
            var color = OrderArrow.ColorOf(look);
            title.text = text;
            title.style.backgroundColor = look != OrderLook.None ? color : more ? new Color(.35f, .38f, .37f) : Color.clear;
            title.style.color = look != OrderLook.None ? new Color(.08f, .095f, .1f) : new Color(.93f, .92f, .87f);
            box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = look != OrderLook.None ? color : new Color(.5f, .53f, .52f);
            UiParts.Show(row, more);
            UiParts.Show(peace, remark != null);
            UiParts.Show(note, remark != null);
            note.text = remark ?? "";
            UiParts.Show(flag, country >= 0);
            flag.RemoveFromClassList("aim-flag--stock");
            if (country >= 0) UiParts.SetPicture(flag, art.Flag(country));
            UiParts.Show(units, before != "");
            units.text = before;
            UiParts.Show(left, after != "");
            left.text = after;
            left.style.color = look == OrderLook.Lose ? new Color(1f, .54f, .44f) : color;
            UiParts.Show(war, enemy >= 0);
            UiParts.Show(foeFlag, enemy >= 0);
            if (enemy >= 0) UiParts.SetPicture(foeFlag, art.Flag(enemy));
            UiParts.Show(foes, enemy >= 0);
            foes.text = against;
            UiParts.Show(time, seconds >= 0);
            if (seconds >= 0) clock.text = GameText.Duration(seconds);
        }

        /// <summary>Above the finger where it covers nothing, else beside or below it.</summary>
        public void Place(Vector2 finger)
        {
            if (docked || root.panel == null || box.style.display == DisplayStyle.None) return;
            var at = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(finger.x, Screen.height - finger.y));
            float w = box.layout.width, h = box.layout.height, width = root.layout.width, height = root.layout.height;
            if (float.IsNaN(w) || w <= 0) { w = 280; h = 120; }
            float x = Mathf.Clamp(at.x - w / 2, 12, width - w - 12), y = at.y - h - 84, top = Top + 8;
            if (y < top)
            {
                y = Mathf.Clamp(at.y - h / 2, top, height - h - 12);
                x = at.x - w - 70 > 12 ? at.x - w - 70 : at.x + 70;
                if (x + w > width - 12)
                {
                    x = Mathf.Clamp(at.x - w / 2, 12, width - w - 12);
                    y = at.y + 70;
                }
            }
            y = Mathf.Min(y, height - h - 12);
            box.style.left = x;
            box.style.top = y;
        }

        float Top => root.Q(className: "top").worldBound.yMax;

        /// <summary>"3" or "0-4".</summary>
        public static string Range(int a, int b) => a == b ? a.ToString() : $"{Mathf.Min(a, b)}-{Mathf.Max(a, b)}";
        public static string Sum(IEnumerable<int> sizes) => string.Join("+", sizes);
    }

    /// <summary>Two crossed swords, light enough for the dark box.</summary>
    public class SwordIcon : VisualElement
    {
        public SwordIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("aim-swords");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var c = contentRect.center;
                float r = contentRect.width / 2;
                p.strokeColor = resolvedStyle.color;
                p.lineWidth = 3.4f;
                p.lineCap = LineCap.Round;
                for (int s = -1; s <= 1; s += 2)
                {
                    void Line(float x, float y, float u, float v)
                    {
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(x * s, y) * r);
                        p.LineTo(c + new Vector2(u * s, v) * r);
                        p.Stroke();
                    }
                    Line(-.75f, -.8f, .75f, .75f);
                    Line(.15f, .75f, .8f, .1f);
                }
            };
        }
    }

    /// <summary>A small clock face.</summary>
    public class ClockIcon : VisualElement
    {
        public ClockIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("aim-clock");
            generateVisualContent += context =>
            {
                var p = context.painter2D;
                var c = contentRect.center;
                float r = contentRect.width * .42f;
                p.strokeColor = resolvedStyle.color;
                p.lineWidth = 2.6f;
                p.BeginPath();
                p.Arc(c, r, 0, 360);
                p.ClosePath();
                p.Stroke();
                p.BeginPath();
                p.MoveTo(c - new Vector2(0, r * .6f));
                p.LineTo(c);
                p.LineTo(c + new Vector2(r * .5f, r * .25f));
                p.Stroke();
            };
        }
    }
}
