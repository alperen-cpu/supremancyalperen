using System;

namespace Game.Rules
{
    /// <summary>What a computer country researches and how it saves up for it.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Hours over which it puts the price of the next step aside, by step.</summary>
        static readonly double[] savingHours = { 6, 10, 16, 24 };

        /// <summary>The step it saves for, or -1, and since when.</summary>
        int wish = -1;
        double wishSince;
        /// <summary>Money and steel other orders have to leave alone for now.</summary>
        double keepMoney, keepSteel;

        void Study()
        {
            keepMoney = keepSteel = 0;
            if (neutral || world.ResearchOf(Country).Active) return;
            if (wish < 0 || !world.IsOpen(Country, (Tech)wish))
            {
                wish = Wish();
                wishSince = world.Time;
                if (wish < 0) return;
            }
            // With the enemy at the gates every coin goes to the troops.
            if (!Calm()) return;
            if (world.Research(Country, (Tech)wish) == CommandResult.Ok)
            {
                wish = -1;
                return;
            }
            var cost = Balance.Of((Tech)wish);
            double part = Math.Min(1, (world.Time - wishSince) / World.Hour / savingHours[Balance.StepOf((Tech)wish)]);
            keepMoney = cost.money * part;
            keepSteel = cost.steel * part;
        }

        /// <summary>Whether it can pay this without touching what it saves.</summary>
        bool Spares(Cost cost) =>
            (cost.money <= 0 || world.StockOf(Country, Resource.Money) - cost.money >= keepMoney) && (cost.steel <= 0 || world.StockOf(Country, Resource.Steel) - cost.steel >= keepSteel);

        int Wish()
        {
            int best = -1;
            double most = 0;
            bool coast = SeaFoe();
            int planes = 0, ships = 0;
            foreach (int p in mine) planes += world.UnitsOf(p, Unit.Plane);
            foreach (var f in world.Fleets) if (f.Owner == Country) ships += f.CountOf(Unit.Warship);
            // Islands and long coasts look to the sea.
            double shore = 0;
            foreach (int p in mine) if (world.PortsOf(p).Count > 0) shore += 1.0 / mine.Count;
            foreach (var t in Balance.Techs)
            {
                if (!world.IsOpen(Country, t)) continue;
                int step = Balance.StepOf(t);
                double liking = Balance.BranchOf(t) switch
                {
                    Branch.Land => By(1.3, 1.1, 1),
                    Branch.Air => planes >= 4 ? 1.4 : planes >= 2 ? 1 : .4,
                    Branch.Sea => (ships >= 2 ? 1.4 : ships == 1 ? 1.2 : coast ? .8 : .15) + (coast || ships > 0 ? .8 * shore : 0),
                    _ => By(.9, 1.1, 1.2)
                };
                // A branch once begun is worth finishing, for its best step comes last.
                liking *= (1 + .15 * step) * (.7 + .6 * random.NextDouble());
                if (liking <= most) continue;
                most = liking;
                best = (int)t;
            }
            return best;
        }
    }
}
