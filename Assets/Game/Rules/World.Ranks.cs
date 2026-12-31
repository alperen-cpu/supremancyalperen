using System;

namespace Game.Rules
{
    /// <summary>Armies that win battles become better at it. Fresh troops water their experience down, and it is lost with the army.</summary>
    public sealed partial class World
    {
        /// <summary>The army has a higher rank now.</summary>
        public event Action<Army> ArmyPromoted;
        /// <summary>A country has shot down planes (true) or sunk ships (false), and how many.</summary>
        public event Action<int, bool, int> Scored;

        /// <summary>How much harder an army of this rank hits.</summary>
        static double Drill(Army a) => 1 + Balance.RankForce(a.Rank);

        /// <summary>This army leaves a battle in which one of its enemies fell.</summary>
        void Honour(Army a, Battle battle)
        {
            if (a.IsFleet || !battle.fallen.Exists(foe => AtWar(foe, a.Owner))) return;
            int before = a.Rank;
            a.wins = Math.Min(Balance.MostWins, a.wins + 1);
            if (a.Rank > before) ArmyPromoted?.Invoke(a);
        }

        /// <summary>Two parts become one army; new recruits have won nothing.</summary>
        static double Mixed(double wins, int size, double otherWins, int otherSize) =>
            size + otherSize == 0 ? 0 : (wins * size + otherWins * otherSize) / (size + otherSize);

        void Score(int country, bool planes, int count)
        {
            if (count > 0) Scored?.Invoke(country, planes, count);
        }
    }
}
