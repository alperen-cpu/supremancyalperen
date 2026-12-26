using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// Alliances in matches among friends: at most three countries, all of them allied with each other, and whoever
    /// walks out may not start a war for a day. Matches against computers keep the plain rules.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>A match among people.</summary>
        public bool Friends { get; internal set; }

        /// <summary>When each country may declare war again after breaking an alliance.</summary>
        double[] calmUntil;

        /// <summary>Game seconds until a country that broke an alliance may start a war.</summary>
        public double OathLeft(int country) => System.Math.Max(0, calmUntil[country] - Time);

        /// <summary>The country and everybody allied with it.</summary>
        public List<int> PactOf(int country)
        {
            var pact = new List<int> { country };
            for (int c = 0; c < CountryCount; c++) if (c != country && relations[country, c] == Relation.Alliance) pact.Add(c);
            return pact;
        }

        CommandResult CanAlly(int a, int b)
        {
            if (!Friends) return CommandResult.Ok;
            List<int> left = PactOf(a), right = PactOf(b);
            if (left.Count + right.Count > Balance.PactSize) return CommandResult.AllianceFull;
            foreach (int x in left)
                foreach (int y in right) if (relations[x, y] == Relation.War) return CommandResult.WarInTheWay;
            return CommandResult.Ok;
        }

        /// <summary>Everybody on one side becomes the ally of everybody on the other.</summary>
        void Ally(int a, int b)
        {
            List<int> left = PactOf(a), right = PactOf(b);
            foreach (int x in left)
                foreach (int y in right) SetRelation(x, y, Relation.Alliance);
        }

        CommandResult LeavePact(int country)
        {
            if (rehearsing) return CommandResult.Ok;
            calmUntil[country] = Time + Balance.OathHours * Hour;
            foreach (int ally in PactOf(country)) if (ally != country) SetRelation(country, ally, Relation.Peace);
            return CommandResult.Ok;
        }
    }
}
