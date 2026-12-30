using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>How a computer country keeps conquered cities quiet, and what it does when it is back on the map.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Unrest at which it sends somebody. Those who seldom look have to do so early.</summary>
        double Alarm => skill.sharp ? .3 : skill.retreats ? .45 : .12;

        /// <summary>The same for one city: with an agent in it there is less time.</summary>
        double AlarmAt(int province) => world.InciterOf(province) >= 0 ? Alarm / 2 : Alarm;

        /// <summary>Infantry that has to stay so that the city does not rise.</summary>
        int Watch(int province) => world.OwnerOf(province) == Country && world.UnrestOf(province) >= AlarmAt(province) / 2 && world.PressureOf(province) > 0 ? Balance.CalmGarrison : 0;

        /// <summary>Sends troops into cities that rise or are about to.</summary>
        void KeepOrder()
        {
            foreach (int p in mine) if (world.InRevolt(p)) PutDown(p);
            var restless = mine.FindAll(p => !world.InRevolt(p) && world.UnrestOf(p) >= AlarmAt(p) && world.PressureOf(p) > 0 && Threat(p) <= 0);
            restless.Sort((a, b) => world.UnrestOf(a) != world.UnrestOf(b) ? world.UnrestOf(b).CompareTo(world.UnrestOf(a)) : a.CompareTo(b));
            foreach (int p in restless)
            {
                int there = 0;
                foreach (var a in world.Armies) if (a.Owner == Country && a.Target == p) there += a.Size;
                if (there >= Balance.CalmGarrison) continue;
                foreach (var a in ByArrival(p, 16))
                {
                    if (a.OnRoad || a.From == p) continue;
                    int spare = a.CountOf(Unit.Infantry) - Math.Max(Watch(a.From), world.IsCapital(a.From) ? 1 : 0);
                    if (spare <= 0) continue;
                    var part = new int[Balance.UnitCount];
                    part[(int)Unit.Infantry] = Math.Min(spare, Balance.CalmGarrison - there);
                    if (!Send(a, p, part)) continue;
                    there += part[(int)Unit.Infantry];
                    if (there >= Balance.CalmGarrison) break;
                }
            }
            // Small garrisons stay where they are, and so does whoever is on the way to become one.
            free.RemoveAll(a => !a.Alive || a.Size <= Balance.CalmGarrison && (Watch(a.Target) > 0 || world.OwnerOf(a.Target) == Country && world.InRevolt(a.Target)));
        }

        /// <summary>
        /// Stirs up a city of an enemy that nobody guards, where it leads to a revolt within hours. Never more than two agents
        /// against one country at a time, and beginners among the bots leave it alone.
        /// </summary>
        void Incite()
        {
            if (neutral || !skill.retreats || foes.Count == 0 || world.Plan != null || !Spares(Balance.Agent.Times(1)) || world.AgentOf(Country) >= 0 || !Calm()) return;
            if (random.NextDouble() > .6 * skill.hours) return;
            var agents = new int[world.CountryCount];
            for (int p = 0; p < world.ProvinceCount; p++) if (world.InciterOf(p) >= 0) agents[world.OwnerOf(p)]++;
            int best = -1;
            double most = 0;
            for (int p = 0; p < world.ProvinceCount; p++)
            {
                int foe = world.OwnerOf(p);
                if (!world.AtWar(Country, foe) || agents[foe] >= Balance.MostRevolts || world.Try(Rules.Command.Incite(Country, p)) != CommandResult.Ok) continue;
                double alone = world.RevoltLeft(p) / World.Hour, stirred = world.RevoltLeft(p, true) / World.Hour;
                if (alone < 4 || stirred > 14) continue;
                double worth = alone - stirred + (world.FirstOwnerOf(p) == Country ? 12 : 0) + (world.IsCapital(p) ? 6 : 0);
                if (worth > most) (best, most) = (p, worth);
            }
            if (best >= 0) world.Incite(Country, best);
        }

        /// <summary>Brings enough troops to a city in revolt, if there are any.</summary>
        void PutDown(int province)
        {
            var crowd = new Force();
            crowd.Put(world, world.FirstOwnerOf(province), (int)Unit.Infantry, world.RebelsOf(province) * Balance.HitPoints(Unit.Infantry));
            Force us = new Force();
            var chosen = new List<Army>();
            foreach (var a in ByArrival(province, 12))
            {
                chosen.Add(a);
                if (Forecast(crowd, us.Add(world, a), FortCover(province)) > 0) continue;
                foreach (var c in chosen)
                {
                    March(c, province);
                    free.Remove(c);
                }
                return;
            }
        }

        /// <summary>Its country is back: it looks for friends among the enemies of its old master.</summary>
        public void Rise()
        {
            // Whoever comes back is at war with nobody else.
            int master = 0;
            while (master < memory.Length - 1 && !world.AtWar(Country, master)) master++;
            target = -1;
            answer = Never;
            // They celebrate first and hold on to their city.
            think = world.Time + 6 * World.Hour;
            firstWar = grown = world.Time;
            for (int c = 0; c < memory.Length; c++) memory[c] = new Memory { since = world.Time, moved = world.Time };
            if (neutral || Mind == Mind.Sleeps) return;
            for (int c = 0; c < memory.Length; c++) if (c != Country && playable[c] && !world.HasFallen(c) && world.AtWar(c, master)) Ask(c, Relation.Alliance);
        }
    }
}
