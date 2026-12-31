using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    public static class RankText
    {
        static readonly string[] names = { "Er", "Onbaşı", "Çavuş", "Başçavuş" };

        public static string Name(int rank) => names[rank];
        public static string Force(int rank) => $"+%{Balance.RankForce(rank) * 100:0} güç";
        /// <summary>What it still takes, or that there is no more.</summary>
        public static string Next(Army a) => a.Rank == Balance.MostArmyRank ? "En yüksek rütbe" : $"{Name(a.Rank + 1)} için {Balance.WinsFor(a.Rank + 1) - a.Wins} savaş";
    }

    /// <summary>A metal plate under the top bar: an army of the player has a new rank.</summary>
    public class RankBand
    {
        const float Seconds = 4.2f;
        const int Most = 3;

        readonly VisualElement root, band, badge;
        readonly Label title, words;
        readonly GameArt art;
        readonly Queue<(int rank, string title, string words)> waiting = new();
        float since = -99;

        public RankBand(VisualElement root, GameArt art)
        {
            (this.root, this.art) = (root, art);
            band = UiParts.Box(null, "rank-band");
            badge = UiParts.Box(band, "rank-band-badge");
            var side = UiParts.Box(band, "rocket-words");
            title = UiParts.Text(side, "", "rank-band-title");
            words = UiParts.Text(side, "", "rank-band-text");
            root.Insert(root.IndexOf(root.Q("projects")), band);
            UiParts.Show(band, false);
        }

        public void Tell(string city, Army a)
        {
            // After a day of many battles the first few say enough.
            if (waiting.Count >= Most) return;
            waiting.Enqueue((a.Rank, $"{city} ordun {RankText.Name(a.Rank).ToLower(new System.Globalization.CultureInfo("tr-TR"))} oldu", $"{a.Wins} savaş kazandı · {RankText.Force(a.Rank)}"));
        }

        /// <param name="on">False while something else lies there.</param>
        public void Tick(bool on)
        {
            float t = Time.unscaledTime - since;
            if (t >= Seconds && waiting.Count > 0 && on && !Alarmed())
            {
                var (rank, head, text) = waiting.Dequeue();
                UiParts.SetPicture(badge, art.Badge(rank));
                (title.text, words.text) = (head, text);
                since = Time.unscaledTime;
                t = 0;
            }
            bool told = on && t < Seconds;
            UiParts.Show(band, told);
            if (!told) return;
            float k = Mathf.SmoothStep(0, 1, t / .3f) * (1 - Mathf.SmoothStep(0, 1, (t - Seconds + .45f) / .4f));
            band.style.opacity = k;
            band.style.translate = new Translate(0, (k - 1) * 50);
            band.style.top = root.Q(className: "top").worldBound.yMax + 118;
        }

        bool Alarmed()
        {
            bool shown = false;
            root.Query(className: "rocket-band").ForEach(b => shown |= b.resolvedStyle.display != DisplayStyle.None);
            return shown;
        }
    }
}
