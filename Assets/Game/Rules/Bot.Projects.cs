using System;

namespace Game.Rules
{
    /// <summary>How a computer country builds its great works, and what it does about a rocket that would win.</summary>
    internal sealed partial class Bot
    {
        const double FirstProject = 7.2 * World.Day;

        /// <summary>
        /// Starts the next great work in the safest city. Null when there is nothing to do, false when money is put aside for it.
        /// </summary>
        bool? Grow()
        {
            if (neutral || Mind != Mind.Plays || !world.HasProjects || Character == Character.Aggressive || world.ProjectOf(Country).Active) return null;
            int next = world.NextProject(Country);
            // People who hurry are ahead of the computer.
            if (next < 0 || world.Time < FirstProject || world.GrownCities(Country) < Balance.ProjectCities) return null;
            int best = -1;
            double most = double.MinValue;
            var can = CommandResult.Invalid;
            foreach (int p in mine)
            {
                var may = world.Try(Rules.Command.Project(Country, p));
                if (may != CommandResult.Ok && may != CommandResult.TooExpensive || Threat(p) > 0) continue;
                double score = (world.IsCapital(p) ? 1 : 0) - Exposure(p) + Math.Min(Front(p), 1500) / 500;
                if (score <= most) continue;
                (most, best, can) = (score, p, may);
            }
            if (best < 0) return null;
            if (can == CommandResult.Ok) return world.StartProject(Country, best) == CommandResult.Ok;
            // Half of the time troops come first, or there would be nobody left to guard it.
            bool rich = OnlyMoneyLacks(Balance.Of((Project)next));
            return rich && Calm() && (foes.Count == 0 || Character == Character.Defensive) && random.Next(2) == 0 ? false : null;
        }

        /// <summary>Brings a few cities to the last level of industry, so that the great works can begin.</summary>
        bool? Ripen() => world.HasProjects && world.NextProject(Country) >= 0
            ? Raise(Building.Industry, Balance.ProjectCities, 2, false) ?? Raise(Building.Industry, Balance.ProjectCities, 3, false) : null;

        /// <summary>A country that wins with its rocket if nobody stops it.</summary>
        bool Launches(int country) => world.LaunchLeft(country) >= 0 && !world.Endless && world.PointsOf(country) + Balance.ProjectPoints >= Balance.VictoryProvinces;

        /// <summary>Somebody begins to build a space base: time to look at the map again, and no time for old friends.</summary>
        public void HearOfRocket(int country)
        {
            if (country == Country || neutral || Mind == Mind.Sleeps || !Launches(country)) return;
            think = Math.Min(think, world.Time + random.Next(5, 60) * 60);
            if (Mind != Mind.Plays) return;
            firstWar = Math.Min(firstWar, world.Time);
            if (Character != Character.Defensive && world.RelationOf(Country, country) == Relation.Alliance) world.BreakAlliance(Country, country);
        }
    }
}
