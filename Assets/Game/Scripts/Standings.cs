using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game
{
    /// <summary>Who owns how much, as a list of flags and bars towards victory.</summary>
    public static class Standings
    {
        public static void Fill(VisualElement box, GameSession session, MapData data, GameArt art)
        {
            box.Clear();
            var w = session.World;
            var order = new List<int>();
            for (int c = 0; c < data.countries.Length; c++) if (w.Plan?.Active[c] ?? data.countries[c].playable) order.Add(c);
            // Teams stand together, the player's first.
            int Group(int c) => w.Fixed(c, session.Player) || c == session.Player ? w.SameTeam(c, session.Player) ? 0 : 1 : 0;
            int Points(int c) => w.OilOf(c) * 1000 + ScenarioText.Points(w, c);
            order.Sort((a, b) => Group(a) != Group(b) ? Group(a).CompareTo(Group(b)) : Points(b) != Points(a) ? Points(b).CompareTo(Points(a)) : a.CompareTo(b));
            foreach (int c in order)
            {
                var (part, count) = ScenarioText.Rank(w, c, session.Goal);
                var side = Sides.Of(w, session.Player, c);
                var row = UiParts.Box(box, "rank");
                row.EnableInClassList("rank--own", c == session.Player);
                row.EnableInClassList("rank--out", w.HasFallen(c));
                UiParts.Picture(row, art.Flag(c), "log-flag");
                UiParts.Text(row, data.countries[c].name, "rank-name");
                var fill = UiParts.Box(UiParts.Box(row, "order-bar"), "order-fill");
                fill.style.width = Length.Percent(Mathf.Min(100, 100 * part));
                fill.style.backgroundColor = side.Bright();
                UiParts.Text(row, count, "rank-count");
                var mark = UiParts.Box(row, "rank-mark");
                if (side == Side.Enemy) UiParts.SetPicture(mark, art.Of(Icon.War));
                if (side == Side.Ally) UiParts.SetPicture(mark, art.Of(Icon.Alliance));
            }
        }
    }
}
