using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>What the player has earned on this device, in all matches together.</summary>
    public static class MedalBox
    {
        const string Key = "madalya";
        static Medals mine;

        public static Medals Mine => mine ??= Medals.Of(PlayerPrefs.GetString(Key, ""));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => mine = null;

        public static void Keep(bool now)
        {
            PlayerPrefs.SetString(Key, Mine.ToString());
            if (now) PlayerPrefs.Save();
        }
    }

    public static class MedalText
    {
        static readonly (string name, string did, string todo)[] texts =
        {
            ("Sanayi", "{0} şehrin sanayisini son seviyeye çıkardın", "{0} şehrin sanayisini son seviyeye çıkar"),
            ("Barış", "{0} günü savaşsız geçirdin", "{0} günü savaşsız geçir"),
            ("Ticaret", "{0} ticaret yolu açtın", "{0} ticaret yolu aç"),
            ("Uzay", "{0} uydu fırlattın", "{0} uydu fırlat"),
            ("Kale", "Kendi şehrinde {0} savaş kazandın", "Kendi şehrinde {0} savaş kazan"),
            ("Fatih", "{0} şehir fethettin", "{0} şehir fethet"),
            ("Deniz", "{0} gemi batırdın", "{0} gemi batır"),
            ("Hava", "{0} uçak düşürdün", "{0} uçak düşür")
        };
        static readonly string[] grades = { "", "Bronz", "Gümüş", "Altın" };

        public static string Name(Medal m) => texts[(int)m].name;
        public static string Did(Medal m, int count) => string.Format(texts[(int)m].did, count);
        public static string ToDo(Medal m, int count) => string.Format(texts[(int)m].todo, count);
        public static string Of(Grade g) => grades[(int)g];
        public static string Loud(string text) => text.ToUpper(new System.Globalization.CultureInfo("tr-TR"));

        /// <summary>Small pictures of the best medals somebody has, and how many more there are.</summary>
        public static void Row(VisualElement parent, GameArt art, int badge, int most)
        {
            var all = new List<(Medal medal, Grade grade)>();
            foreach (Medal m in Enum.GetValues(typeof(Medal)))
                if (Medals.GradeIn(badge, m) is > Grade.None and var g) all.Add((m, g));
            if (all.Count == 0) return;
            all.Sort((a, b) => a.grade != b.grade ? b.grade.CompareTo(a.grade) : a.medal.CompareTo(b.medal));
            var row = UiParts.Box(parent, "medal-row");
            for (int i = 0; i < all.Count && i < most; i++) UiParts.Picture(row, art.Coin(all[i].medal, all[i].grade), "medal-coin");
            if (all.Count > most) UiParts.Text(row, "+" + (all.Count - most), "medal-more");
        }
    }

    /// <summary>A page over everything else that lies on dark velvet and keeps clear of the edges of the phone.</summary>
    public abstract class VelvetPage : VisualElement
    {
        protected static readonly Color Dark = new Color32(22, 4, 7, 255);
        protected bool Wide { get; private set; }
        protected Rect Inside { get; private set; }

        protected VelvetPage(VisualElement root)
        {
            AddToClassList("velvet");
            root.Add(this);
            RegisterCallback<GeometryChangedEvent>(_ => Fit());
            UiParts.Show(this, false);
        }

        public bool IsOpen { get; private set; }

        protected void Open(bool open)
        {
            IsOpen = open;
            UiParts.Show(this, open);
            if (!open) return;
            BringToFront();
            Fit();
        }

        void Fit()
        {
            if (panel == null || !IsOpen || float.IsNaN(layout.width) || layout.width < 1) return;
            var safe = Screen.safeArea;
            var from = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMin, Screen.height - safe.yMax));
            var to = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMax, Screen.height - safe.yMin));
            Inside = Rect.MinMaxRect(from.x, from.y, to.x, to.y);
            Wide = layout.width > layout.height;
            Arrange(layout.width, layout.height);
        }

        protected abstract void Arrange(float width, float height);

        protected static void Put(VisualElement e, float x, float y, float width, float height)
        {
            (e.style.left, e.style.top, e.style.width, e.style.height) = (x, y, width, height);
        }
    }

    /// <summary>A medal has just been earned.</summary>
    public class MedalMoment : VelvetPage
    {
        const float Rise = .9f;

        readonly GameArt art;
        readonly VisualElement picture, words;
        readonly Label over, title, grade, reason;
        readonly Button end, all;
        Medal medal;
        float since;

        /// <summary>Called when it is put away; true when the player wants to see all medals.</summary>
        public event Action<bool> Closed;

        public MedalMoment(VisualElement root, GameArt art) : base(root)
        {
            this.art = art;
            name = "medalMoment";
            picture = UiParts.Box(this, "medal-picture");
            over = UiParts.Text(this, "ÜSTÜN HİZMET", "medal-over");
            words = UiParts.Box(this, "medal-words");
            title = UiParts.Text(words, "", "medal-title");
            words.Add(new GoldLine());
            grade = UiParts.Text(words, "", "medal-grade");
            reason = UiParts.Text(words, "", "medal-reason");
            end = new Button(() => Close(false)) { text = "DEVAM", name = "medalEnd" };
            end.AddToClassList("medal-end");
            words.Add(end);
            all = new Button(() => Close(true)) { text = "Bütün madalyalar", name = "medalAll" };
            all.AddToClassList("medal-all");
            words.Add(all);
        }

        /// <param name="fresh">Just earned; otherwise only looked at again.</param>
        public void Begin(Medal m, Grade g, bool fresh)
        {
            medal = m;
            since = Time.unscaledTime;
            picture.style.backgroundImage = new StyleBackground(art.Close(m, g));
            over.text = fresh ? "ÜSTÜN HİZMET" : "MADALYAN";
            title.text = MedalText.Loud(MedalText.Name(m)) + " MADALYASI";
            grade.text = MedalText.Loud(MedalText.Of(g));
            reason.text = MedalText.Did(m, fresh ? Medals.GoalOf(m, g) : MedalBox.Mine.DoneOf(m));
            UiParts.Show(all, fresh);
            Open(true);
            Tick();
        }

        void Close(bool toAll)
        {
            if (!IsOpen) return;
            Open(false);
            var texture = picture.style.backgroundImage.value.texture;
            picture.style.backgroundImage = StyleKeyword.None;
            if (texture) Resources.UnloadAsset(texture);
            Closed?.Invoke(toAll);
        }

        protected override void Arrange(float width, float height)
        {
            EnableInClassList("velvet--wide", Wide);
            // How much of its picture the medal takes; the wings of one reach nearly to the sides.
            float across = medal == Medal.Air ? .94f : .7f;
            const float tall = .8f;
            if (Wide)
            {
                float half = width * .5f, high = Mathf.Min(Inside.height * .92f / tall, (half - Inside.xMin) / across * 4 / 3);
                Put(picture, Inside.xMin + (half - Inside.xMin) / 2 - high * 3 / 8, height / 2 - high / 2, high * 3 / 4, high);
                Put(over, half, Inside.yMin + 90, Inside.xMax - half, 60);
                Put(words, half, Inside.yMin + 190, Inside.xMax - half, Inside.height - 220);
            }
            else
            {
                float top = Inside.yMin + 150, room = Inside.yMax - top - 690, high = Mathf.Min(room / tall, width / across * 4 / 3);
                Put(picture, width / 2 - high * 3 / 8, top + room / 2 - high / 2, high * 3 / 4, high);
                Put(over, 0, Inside.yMin + 80, width, 60);
                Put(words, 0, Inside.yMax - 680, width, 680);
            }
        }

        public void Tick()
        {
            if (!IsOpen) return;
            float t = Time.unscaledTime - since, k = Mathf.SmoothStep(0, 1, t / Rise);
            picture.style.opacity = k;
            picture.style.scale = new Scale(Vector3.one * (1.12f - .12f * k));
            over.style.opacity = Mathf.SmoothStep(0, 1, (t - .3f) / .5f);
            words.style.opacity = Mathf.SmoothStep(0, 1, (t - .6f) / .5f);
        }
    }

    /// <summary>The case with a well for every medal.</summary>
    public class MedalCase : VelvetPage
    {
        const string Hint = "Bir yuvaya dokun, nasıl kazanılacağını gör";
        /// <summary>The shape of a cell in its picture.</summary>
        const float Across = 559, Up = 512;

        readonly GameArt art;
        readonly Label title, hint;
        readonly VisualElement line, grid, shade;
        readonly Button close;
        readonly (Button box, Label name, Label count)[] wells = new (Button, Label, Label)[Medals.Count];

        public event Action Closed;
        /// <summary>One the player has was tapped.</summary>
        public event Action<Medal> Picked;

        public MedalCase(VisualElement root, GameArt art) : base(root)
        {
            this.art = art;
            name = "medalCase";
            grid = UiParts.Box(this, "medal-grid");
            for (int i = 0; i < wells.Length; i++)
            {
                var m = (Medal)i;
                var box = new Button(() => Tap(m)) { name = "well" + i };
                box.AddToClassList("medal-well");
                grid.Add(box);
                var plate = UiParts.Box(box, "medal-plate");
                wells[i] = (box, UiParts.Text(plate, MedalText.Loud(MedalText.Name(m)), "medal-name"), UiParts.Text(plate, "", "medal-count"));
            }
            shade = UiParts.Box(this, "medal-shade");
            shade.generateVisualContent += Shade;
            title = UiParts.Text(this, "MADALYALAR", "medal-head");
            Add(line = new GoldLine());
            hint = UiParts.Text(this, Hint, "medal-hint");
            close = UiParts.Cross(new Button(() => { Open(false); Closed?.Invoke(); }) { name = "medalClose" });
            close.AddToClassList("close");
            close.AddToClassList("medal-close");
            Add(close);
        }

        public void Begin()
        {
            hint.text = Hint;
            var mine = MedalBox.Mine;
            for (int i = 0; i < wells.Length; i++)
            {
                var m = (Medal)i;
                var g = mine.GradeOf(m);
                var (box, _, count) = wells[i];
                box.style.backgroundImage = new StyleBackground(art.Well(m, g));
                box.EnableInClassList("medal-well--empty", g == Grade.None);
                box.EnableInClassList("medal-well--full", g == Grade.Gold);
                count.text = g == Grade.Gold ? "" : $"{mine.DoneOf(m)}/{mine.NextGoal(m)}";
                UiParts.Show(count, g != Grade.Gold);
            }
            Open(true);
        }

        void Tap(Medal m)
        {
            var mine = MedalBox.Mine;
            var g = mine.GradeOf(m);
            hint.text = g == Grade.Gold ? MedalText.Did(m, mine.DoneOf(m)) : $"{MedalText.Of(g + 1)} için {Lower(MedalText.ToDo(m, mine.NextGoal(m)))}";
            if (g > Grade.None) Picked?.Invoke(m);
        }

        static string Lower(string text) => char.ToLower(text[0], new System.Globalization.CultureInfo("tr-TR")) + text[1..];

        protected override void Arrange(float width, float height)
        {
            int columns = Wide ? 4 : 2, rows = Medals.Count / columns;
            float top = Inside.yMin + (Wide ? 132 : 200), room = Inside.yMax - top - 10;
            float cell = Mathf.Min((Wide ? Inside.width : width) / columns, room / rows * Across / Up);
            float wide = cell * columns, high = cell * Up / Across * rows, left = Wide ? Inside.center.x - wide / 2 : (width - wide) / 2, down = top + (room - high) / 2;
            Put(grid, left, down, wide, high);
            Put(shade, left, down, wide, high);
            for (int i = 0; i < wells.Length; i++)
            {
                Put(wells[i].box, i % columns * cell, i / columns * cell * Up / Across, cell, cell * Up / Across);
                float size = cell * .064f;
                wells[i].name.style.fontSize = wells[i].count.style.fontSize = size;
            }
            Put(title, 0, Inside.yMin + (Wide ? 14 : 44), width, 70);
            line.style.top = Inside.yMin + (Wide ? 84 : 116);
            line.style.left = width / 2 - 250;
            Put(hint, 0, Inside.yMin + (Wide ? 90 : 130), width, 44);
            (close.style.top, close.style.right) = (Inside.yMin + (Wide ? 14 : 44), width - Inside.xMax + 24);
        }

        /// <summary>The velvet of the pictures runs out into the dark.</summary>
        void Shade(MeshGenerationContext context)
        {
            var r = shade.contentRect;
            Color full = Dark, none = Dark;
            none.a = 0;
            const float edge = 70;
            void Side(Rect at, Color a, Color b, Color c, Color d) => FacePaint.Quad(context, at, a, b, c, d);
            Side(new Rect(r.x, r.y, r.width, edge), full, full, none, none);
            Side(new Rect(r.x, r.yMax - edge * .5f, r.width, edge * .5f), none, none, full, full);
            if (Wide)
            {
                // The columns were not taken side by side: a shadow lies where they meet.
                Color deep = Dark;
                deep.a = .92f;
                for (int i = 1; i < 4; i++)
                {
                    float x = r.x + r.width * i / 4;
                    Side(new Rect(x - edge, r.y, edge, r.height), none, deep, deep, none);
                    Side(new Rect(x, r.y, edge, r.height), deep, none, none, deep);
                }
            }
            if (r.x + shade.layout.x < 1) return;
            Side(new Rect(r.x, r.y, edge, r.height), full, none, none, full);
            Side(new Rect(r.xMax - edge, r.y, edge, r.height), none, full, full, none);
        }
    }

    /// <summary>A thin line of old gold that fades to both ends.</summary>
    public class GoldLine : VisualElement
    {
        public GoldLine()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("gold-line");
            generateVisualContent += c =>
            {
                var r = contentRect;
                Color on = new Color32(176, 138, 72, 220), off = on;
                off.a = 0;
                FacePaint.Quad(c, new Rect(r.x, r.y, r.width / 2, r.height), off, on, on, off);
                FacePaint.Quad(c, new Rect(r.center.x, r.y, r.width / 2, r.height), on, off, off, on);
            };
        }
    }
}
