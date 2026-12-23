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
            for (int c = 0; c < data.countries.Length; c++) if (data.countries[c].playable) order.Add(c);
            order.Sort((a, b) => w.CountProvinces(b) != w.CountProvinces(a) ? w.CountProvinces(b).CompareTo(w.CountProvinces(a)) : a.CompareTo(b));
            foreach (int c in order)
            {
                int count = w.CountProvinces(c);
                var side = Sides.Of(w, session.Player, c);
                var row = UiParts.Box(box, "rank");
                row.EnableInClassList("rank--own", c == session.Player);
                row.EnableInClassList("rank--out", w.HasFallen(c));
                UiParts.Picture(row, art.Flag(c), "log-flag");
                UiParts.Text(row, data.countries[c].name, "rank-name");
                var fill = UiParts.Box(UiParts.Box(row, "order-bar"), "order-fill");
                fill.style.width = Length.Percent(Mathf.Min(100, 100f * count / Balance.VictoryProvinces));
                fill.style.backgroundColor = side.Bright();
                UiParts.Text(row, count.ToString(), "rank-count");
                var mark = UiParts.Box(row, "rank-mark");
                if (side == Side.Enemy) UiParts.SetPicture(mark, art.Of(Icon.War));
                if (side == Side.Ally) UiParts.SetPicture(mark, art.Of(Icon.Alliance));
            }
        }
    }
}
