using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>A band across the lower part of the screen: a country that had been wiped out is back.</summary>
    public class RevoltBanner : VisualElement
    {
        const float Seconds = 4.6f;

        readonly VisualElement flag;
        readonly GameArt art;
        readonly Label title, text;
        readonly Queue<(int country, string title, string text)> waiting = new();
        float since;
        bool shown;

        public RevoltBanner(VisualElement root, GameArt art)
        {
            this.art = art;
            pickingMode = PickingMode.Ignore;
            AddToClassList("rise-banner");
            flag = UiParts.Picture(this, art.Flag(0), "rise-flag");
            var words = UiParts.Box(this, "rise-words");
            title = UiParts.Text(words, "", "rise-title");
            text = UiParts.Text(words, "", "rise-text");
            root.Insert(root.IndexOf(root.Q("menu")), this);
            UiParts.Show(this, false);
        }

        public void Tell(int country, string title, string text) => waiting.Enqueue((country, title, text));

        public void Tick()
        {
            float t = Time.unscaledTime - since;
            if (shown && t >= Seconds) UiParts.Show(this, shown = false);
            if (!shown)
            {
                if (waiting.Count == 0) return;
                var now = waiting.Dequeue();
                UiParts.SetPicture(flag, art.Flag(now.country));
                (title.text, text.text) = (now.title, now.text);
                since = Time.unscaledTime;
                t = 0;
                UiParts.Show(this, shown = true);
            }
            float k = Mathf.SmoothStep(0, 1, t / .35f) * (1 - Mathf.SmoothStep(0, 1, (t - Seconds + .45f) / .4f));
            style.opacity = k;
            style.translate = new Translate(0, (1 - k) * 60);
        }
    }
}
