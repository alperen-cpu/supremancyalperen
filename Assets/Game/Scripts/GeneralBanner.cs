using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>A band across the screen when a general of the player gets a star or is wounded.</summary>
    public class GeneralBanner : VisualElement
    {
        const float K = FacePaint.K, Seconds = 3.4f;

        readonly MapView map;
        readonly GeneralFace face;
        readonly Label title, text;
        readonly Queue<(General general, bool hurt, int rank)> waiting = new();
        (General general, bool hurt, int rank) now;
        float since;
        bool shown;

        public GeneralBanner(VisualElement root, MapView map, GameArt art)
        {
            this.map = map;
            pickingMode = PickingMode.Ignore;
            AddToClassList("general-banner");
            generateVisualContent += Draw;
            Add(face = new GeneralFace(art));
            face.AddToClassList("general-banner-face");
            title = UiParts.Text(this, "", "general-banner-name");
            text = UiParts.Text(this, "", "general-banner-text");
            root.Insert(root.IndexOf(root.Q("menu")), this);
            UiParts.Show(this, false);
        }

        public bool Shown => shown;

        public void Tell(General g, bool hurt) => waiting.Enqueue((g, hurt, g.Rank));

        public void Tick()
        {
            float t = Time.unscaledTime - since;
            if (shown && t >= Seconds)
            {
                shown = false;
                UiParts.Show(this, false);
            }
            if (!shown)
            {
                if (waiting.Count == 0) return;
                now = waiting.Dequeue();
                since = Time.unscaledTime;
                t = 0;
                shown = true;
                UiParts.Show(this, true);
                map.Moods.Tell(now.general, now.hurt, Seconds);
                title.text = GeneralText.Name(now.general.Kind);
                text.text = now.hurt ? "Yaralandı" : GeneralText.RankName(now.rank);
                text.style.color = now.hurt ? GeneralText.Hex(0xff9a86) : GeneralText.Gold;
            }
            float k = Mathf.SmoothStep(0, 1, t / .35f) * (1 - Mathf.SmoothStep(0, 1, (t - 3) / .4f));
            style.opacity = k;
            face.Set(now.general.Kind, new Look(now.hurt ? Mood.Sad : Mood.Happy), 72 * K, -1, now.hurt);
            face.style.translate = new Translate((1 - k) * -60 * K, 0);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            Color full = GeneralText.Hex(now.hurt ? 0x461410 : 0x3a2c0e), none = full;
            full.a = .94f;
            none.a = 0;
            float quarter = r.width / 4;
            FacePaint.Quad(context, new Rect(r.xMin, r.yMin, quarter, r.height), none, full, full, none);
            FacePaint.Quad(context, new Rect(r.xMin + quarter, r.yMin, 2 * quarter, r.height), full, full, full, full);
            FacePaint.Quad(context, new Rect(r.xMax - quarter, r.yMin, quarter, r.height), full, none, none, full);
            var p = context.painter2D;
            var line = now.hurt ? GeneralText.Foe : GeneralText.Own;
            line.a = .7f;
            p.fillColor = line;
            foreach (float y in new[] { r.yMin, r.yMax - 2 * K })
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.center.x - 320 * K, y));
                p.LineTo(new Vector2(r.center.x + 320 * K, y));
                p.LineTo(new Vector2(r.center.x + 320 * K, y + 2 * K));
                p.LineTo(new Vector2(r.center.x - 320 * K, y + 2 * K));
                p.ClosePath();
                p.Fill();
            }
            if (now.hurt) return;
            for (int i = 0; i <= now.rank; i++)
            {
                float t = Time.unscaledTime - since - .5f - i * .18f;
                if (t > 0) FacePaint.Star(p, r.center + new Vector2((150 + i * 44) * K, 0), 17 * K * (1 + 1.6f * (1 - Mathf.Clamp01(t / .25f))));
            }
        }
    }
}
