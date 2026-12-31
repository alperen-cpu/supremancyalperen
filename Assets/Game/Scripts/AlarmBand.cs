using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>A wide band under the top bar with a flag and two lines, for what the player must not miss.</summary>
    public class AlarmBand
    {
        const float Seconds = 8;

        readonly VisualElement root, band, flag;
        readonly Label title, words;
        readonly GameArt art;
        float since = -99;

        public AlarmBand(VisualElement root, GameArt art)
        {
            (this.root, this.art) = (root, art);
            band = UiParts.Box(null, "rocket-band");
            flag = UiParts.Picture(band, art.Flag(0), "rocket-flag");
            var side = UiParts.Box(band, "rocket-words");
            title = UiParts.Text(side, "", "rocket-title");
            words = UiParts.Text(side, "", "rocket-text");
            // Below the pages, so that it never covers one that is open.
            root.Insert(root.IndexOf(root.Q("projects")), band);
            UiParts.Show(band, false);
        }

        public void Tell(int country, string head, string text, bool good)
        {
            UiParts.SetPicture(flag, art.Flag(country));
            (title.text, words.text) = (head, text);
            band.EnableInClassList("rocket-band--own", good);
            since = Time.unscaledTime;
        }

        public void Tick(bool on)
        {
            float t = Time.unscaledTime - since;
            bool told = on && t < Seconds;
            UiParts.Show(band, told);
            if (!told) return;
            float k = Mathf.SmoothStep(0, 1, t / .3f) * (1 - Mathf.SmoothStep(0, 1, (t - Seconds + .5f) / .45f));
            band.style.opacity = k;
            band.style.translate = new Translate(0, (k - 1) * 50);
            band.style.top = root.Q(className: "top").worldBound.yMax + 118;
        }
    }
}
