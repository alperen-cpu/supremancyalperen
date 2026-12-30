using System;

namespace Game.Rules
{
    /// <summary>Agents: for money a country stirs up the people of a city its enemy has conquered. Two units in the city put an end to it.</summary>
    public sealed partial class World
    {
        /// <summary>The country whose agent was last in the city, or -1, and until when he works there.</summary>
        int[] inciter;
        double[] inciteEnds;

        /// <summary>Province and the country that now stirs up its people.</summary>
        public event Action<int, int> Incited;
        /// <summary>Province and the country whose agent has been driven out of it by troops.</summary>
        public event Action<int, int> AgentCaught;

        void InitAgents()
        {
            inciter = new int[owner.Length];
            inciteEnds = new double[owner.Length];
            for (int p = 0; p < owner.Length; p++) (inciter[p], inciteEnds[p]) = (-1, -Balance.InciteRest * Hour);
        }

        /// <summary>The country whose agent is at work in the city, or -1.</summary>
        public int InciterOf(int province) => inciter[province] >= 0 && Time < inciteEnds[province] - 1e-6 ? inciter[province] : -1;
        /// <summary>Game seconds the agent still has.</summary>
        public double InciteLeft(int province) => InciterOf(province) < 0 ? 0 : inciteEnds[province] - Time;
        /// <summary>Game seconds in which nobody can stir up this city again; 0 when it is open to it.</summary>
        public double InciteRest(int province) => inciter[province] < 0 ? 0 : Math.Max(0, inciteEnds[province] + Balance.InciteRest * Hour - Time);

        /// <summary>The city in which the agent of this country is at work, or -1.</summary>
        public int AgentOf(int country)
        {
            for (int p = 0; p < owner.Length; p++) if (InciterOf(p) == country) return p;
            return -1;
        }

        public CommandResult Incite(int country, int province)
        {
            if (!Valid(country, province) || fallen[country]) return CommandResult.Invalid;
            if (!AtWar(country, owner[province])) return CommandResult.AtPeace;
            if (InRevolt(province) || PressureOf(province) <= 0) return CommandResult.Invalid;
            if (InciterOf(province) >= 0) return CommandResult.AlreadySo;
            if (GarrisonOf(province) >= Balance.CalmGarrison) return CommandResult.Guarded;
            if (AgentOf(country) >= 0) return CommandResult.Busy;
            if (InciteRest(province) > 0) return CommandResult.Resting;
            if (!CanAfford(country, Balance.Agent)) return CommandResult.TooExpensive;
            if (rehearsing) return CommandResult.Ok;
            Pay(country, Balance.Agent);
            inciter[province] = country;
            inciteEnds[province] = Time + Balance.InciteHours * Hour;
            Incited?.Invoke(province, country);
            ProvinceChanged?.Invoke(province);
            return CommandResult.Ok;
        }

        /// <summary>Anger the agent adds in the hour that has just passed; troops and peace send him home.</summary>
        double Stirred(int province, int garrison)
        {
            int by = inciter[province];
            // His last hour ends right now.
            if (by < 0 || Time > inciteEnds[province] + 1e-6) return 0;
            if (garrison < Balance.CalmGarrison && !fallen[by] && AtWar(by, owner[province])) return Balance.Incitement / Balance.InciteHours;
            bool caught = garrison >= Balance.CalmGarrison && Time < inciteEnds[province] - 1e-6;
            EndIncitement(province);
            if (caught) AgentCaught?.Invoke(province, by);
            return 0;
        }

        void EndIncitement(int province)
        {
            if (inciter[province] >= 0) inciteEnds[province] = Math.Min(inciteEnds[province], Time);
        }

        /// <summary>Full hours until then: tempers change only at those.</summary>
        int HoursUntil(double end) => (int)Math.Max(0, Math.Floor(end / Hour + 1e-9) - Math.Floor(Time / Hour + 1e-9));

        /// <summary>Game seconds until the city rises if nothing changes, or -1 when it is calming down.</summary>
        /// <param name="incited">As if an agent began right now.</param>
        public double RevoltLeft(int province, bool incited = false)
        {
            double pressure = PressureOf(province), share = 1 - GarrisonOf(province) / (double)Balance.CalmGarrison;
            if (InRevolt(province) || pressure <= 0 || share <= 0) return -1;
            double missing = 1 - unrest[province], pace = pressure * share, fast = pace + share * Balance.Incitement / Balance.InciteHours;
            int stirred = StirredHours(province, incited), hours = (int)Math.Ceiling(missing / fast - 1e-9);
            if (hours > stirred) hours = stirred + (int)Math.Ceiling((missing - stirred * fast) / pace - 1e-9);
            return Math.Max(0, hours - Time / Hour % 1) * Hour;
        }

        /// <summary>How angry the people will be when the agent goes, 0 to 1.</summary>
        public double UnrestAfter(int province, bool incited = false)
        {
            double pressure = PressureOf(province), share = 1 - GarrisonOf(province) / (double)Balance.CalmGarrison;
            if (pressure <= 0 || share <= 0) return unrest[province];
            return Math.Min(1, unrest[province] + StirredHours(province, incited) * share * (pressure + Balance.Incitement / Balance.InciteHours));
        }

        int StirredHours(int province, bool incited) => incited ? HoursUntil(Time + Balance.InciteHours * Hour) : InciterOf(province) < 0 ? 0 : HoursUntil(inciteEnds[province]);

        void SyncAgents(Archive s)
        {
            s.All(inciter);
            s.All(inciteEnds);
        }
    }
}
