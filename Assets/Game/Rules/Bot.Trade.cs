using System;

namespace Game.Rules
{
    /// <summary>With whom a computer country trades.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Cities it looks at before it asks one of their owners.</summary>
        const int Offers = 8;

        /// <summary>Somebody wants to trade. Merchants do not think for long.</summary>
        public void Hear(Bid bid)
        {
            if (Mind != Mind.Sleeps) world.AnswerTrade(Country, bid.from, TakesTrade(bid.from));
        }

        bool TakesTrade(int other) => other != target && !Launches(other);

        /// <summary>Now and then it looks for a new partner.</summary>
        void Trade()
        {
            if (neutral || Mind != Mind.Plays || !world.HasTrade || world.CountTrades(Country) >= world.TradeLimitOf(Country)) return;
            if (random.NextDouble() > .12 * skill.hours) return;
            int best = -1;
            double most = 0;
            for (int i = 0; i < Offers; i++)
            {
                int p = random.Next(world.ProvinceCount), other = world.OwnerOf(p);
                if (other == Country || !TakesTrade(other) || world.Time < memory[other].askAgain) continue;
                if (world.PlanTrade(Country, p, out var route) != CommandResult.Ok) continue;
                // Those who will be attacked soon make poor partners, and a long way by sea is easily cut.
                double score = route.Gain * (route.Sea ? .85 : 1) * (.8 + .4 * random.NextDouble());
                if (score <= most) continue;
                (most, best) = (score, p);
            }
            if (best < 0) return;
            memory[world.OwnerOf(best)].askAgain = world.Time + World.Day;
            world.Trade(Country, best);
        }
    }
}
