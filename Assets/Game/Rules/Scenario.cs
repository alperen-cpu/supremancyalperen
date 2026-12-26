using System;

namespace Game.Rules
{
    /// <summary>Kinds of matches. Sent over the network and kept in files: never change the order.</summary>
    public enum Scenario { Free, Blocs, Oil, LastStand, GreatWar }

    /// <summary>What a scenario changes about the usual match. Made by <see cref="MatchMap.PlanOf"/>; a free match has none.</summary>
    public sealed class Plan
    {
        public Scenario Scenario;
        /// <summary>Countries people may take, and those that play at all; the others only defend themselves.</summary>
        public bool[] Seats, Active;
        /// <summary>Countries of one team are allied for good and at war with the other team from the first minute. -1 for none.</summary>
        public int[] Team;
        /// <summary>Provinces that take no part; nobody may enter them.</summary>
        public bool[] Closed;
        /// <summary>Oil cities, or none.</summary>
        public int[] Oil = Array.Empty<int>();
        public ProvinceSpec[] Provinces;
        /// <summary>Game time after which the match is decided.</summary>
        public double Length;
        /// <summary>Provinces a team needs to win, or 0.</summary>
        public int Goal;
        /// <summary>Everybody against everybody from the first minute; who loses the capital is out.</summary>
        public bool Total;
        /// <summary>Attackers get fresh troops every day, more each time.</summary>
        public bool Waves;

        /// <summary>A copy to fill in: the scenario on the usual map.</summary>
        internal static Plan On(Scenario scenario, int countries, int provinces) => new Plan
        {
            Scenario = scenario, Seats = new bool[countries], Active = new bool[countries], Closed = new bool[provinces],
            Team = Array.ConvertAll(new int[countries], _ => -1), Length = Balance.ShortMatch
        };
    }
}
