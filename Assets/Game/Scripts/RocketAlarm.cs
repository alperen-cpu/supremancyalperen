using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Somebody builds a space base: a red band tells it, and as long as it grows gold rings and the hours left mark the city from any distance.</summary>
    public class RocketAlarm
    {
        const float Seconds = 8;

        class Mark
        {
            public VisualElement rings, chip;
            public Label text;
        }

        readonly VisualElement root, band, flag;
        readonly Label title, words;
        readonly GameSession session;
        readonly MapView map;
        readonly Camera cam;
        readonly GameArt art;
        readonly Dictionary<int, Mark> marks = new();
        float since = -99;

        public RocketAlarm(VisualElement root, GameSession session, MapView map, Camera cam, GameArt art)
        {
            (this.root, this.session, this.map, this.cam, this.art) = (root, session, map, cam, art);
            band = UiParts.Box(null, "rocket-band");
            flag = UiParts.Picture(band, art.Flag(0), "rocket-flag");
            var side = UiParts.Box(band, "rocket-words");
            title = UiParts.Text(side, "", "rocket-title");
            words = UiParts.Text(side, "", "rocket-text");
            // Below the pages, so that it never covers one that is open.
            root.Insert(root.IndexOf(root.Q("projects")), band);
            UiParts.Show(band, false);
        }

        public void Tell(int country, string name)
        {
            bool own = country == session.Player;
            UiParts.SetPicture(flag, art.Flag(country));
            string hours = ProjectText.Left(session.World, country).Replace(" sa", " saat");
            title.text = own ? "Uzay üssü kuruluyor" : $"{name} uzay üssünü kuruyor";
            // Points somebody still lacks are told too, or nobody would know why to stop it.
            bool wins = !session.World.Endless && session.World.PointsOf(country) + Balance.ProjectPoints >= Balance.VictoryProvinces;
            words.text = own ? wins ? $"{hours} koru, uydu kalkınca kazanırsın" : $"{hours} koru, uydun bütün orduları gösterecek"
                : wins ? $"{hours} içinde durduramazsanız kazanır" : $"{hours} sonra bütün orduları görecek";
            band.EnableInClassList("rocket-band--own", own);
            since = Time.unscaledTime;
        }

        public void Tick(float zoom, bool on)
        {
            float t = Time.unscaledTime - since;
            bool told = on && t < Seconds;
            UiParts.Show(band, told);
            if (told)
            {
                float k = Mathf.SmoothStep(0, 1, t / .3f) * (1 - Mathf.SmoothStep(0, 1, (t - Seconds + .5f) / .45f));
                band.style.opacity = k;
                band.style.translate = new Translate(0, (k - 1) * 50);
                band.style.top = root.Q(className: "top").worldBound.yMax + 118;
            }
            var w = session.World;
            for (int c = 0; c < w.CountryCount; c++)
            {
                // From close up the plate of the building itself says it.
                bool shown = on && w.LaunchLeft(c) >= 0 && zoom >= MapLabels.CloseFrom;
                if (!marks.TryGetValue(c, out var m))
                {
                    if (!shown) continue;
                    marks[c] = m = Make();
                }
                UiParts.Show(m.rings, shown);
                UiParts.Show(m.chip, shown);
                if (!shown) continue;
                string left = ProjectText.Left(w, c);
                if (m.text.text != left) m.text.text = left;
                var seen = cam.WorldToScreenPoint(map.transform.TransformPoint(map.PointOf(w.SiteOf(c, Project.Space))));
                if (root.panel == null) continue;
                var q = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(seen.x, Screen.height - seen.y));
                (m.rings.style.left, m.rings.style.top) = (q.x, q.y);
                (m.chip.style.left, m.chip.style.top) = (q.x, q.y + 158);
                m.rings.MarkDirtyRepaint();
            }
        }

        Mark Make()
        {
            var m = new Mark { rings = new VisualElement { pickingMode = PickingMode.Ignore }, chip = new VisualElement { pickingMode = PickingMode.Ignore } };
            m.rings.AddToClassList("rocket-rings");
            m.rings.generateVisualContent += Draw;
            m.chip.AddToClassList("plate");
            m.chip.AddToClassList("rocket-chip");
            UiParts.Picture(m.chip, art.Of(Icon.Hammer), "plate-icon");
            m.text = UiParts.Text(m.chip, "", "plate-text");
            root.Insert(0, m.chip);
            root.Insert(0, m.rings);
            return m;
        }

        static void Draw(MeshGenerationContext context)
        {
            var p = context.painter2D;
            float beat = Time.unscaledTime * .5f % 1;
            void Ring(float radius, float width, float alpha)
            {
                p.strokeColor = new Color(1, .8f, .24f, alpha);
                p.lineWidth = width;
                p.BeginPath();
                p.Arc(new Vector2(170, 170), radius, 0, 360);
                p.Stroke();
            }
            Ring(118, 7, 1);
            Ring(118 + 48 * beat, 4, .8f * (1 - beat));
        }
    }
}
