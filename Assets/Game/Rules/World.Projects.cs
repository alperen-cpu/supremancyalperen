using System;

namespace Game.Rules
{
    /// <summary>Saved as numbers: never change the order.</summary>
    public enum Project { Reactor, Port, Space }

    /// <summary>
    /// The way of those who would rather build: a grown country puts up three great works, one after the other and each in another city.
    /// Each counts like some provinces towards victory. The first two bring money, the last one a satellite that sees everybody.
    /// Whoever loses the city loses the work.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The city of each work of a country, by country and project, or -1.</summary>
        internal int[,] sites;
        /// <summary>What each country is building; <see cref="Order.what"/> is the <see cref="Project"/>.</summary>
        Order[] works;
        /// <summary>Game seconds by which bombs have held up the work.</summary>
        double[] heldUp;

        /// <summary>Country, project and city.</summary>
        public event Action<int, Project, int> ProjectStarted;
        public event Action<int, Project, int> ProjectFinished;
        /// <summary>The city was lost, and with it the work.</summary>
        public event Action<int, Project, int> ProjectLost;

        void InitProjects()
        {
            sites = new int[CountryCount, Balance.ProjectCount];
            works = new Order[CountryCount];
            heldUp = new double[CountryCount];
            for (int c = 0; c < CountryCount; c++) for (int k = 0; k < Balance.ProjectCount; k++) sites[c, k] = -1;
        }

        /// <summary>Only a free match has them.</summary>
        public bool HasProjects => Plan == null;

        /// <summary>The city in which the work stands or grows, or -1.</summary>
        public int SiteOf(int country, Project k) => sites[country, (int)k];
        public Order ProjectOf(int country) => works[country];
        public bool HasBuilt(int country, Project k) => sites[country, (int)k] >= 0 && !(works[country].Active && works[country].what == (int)k);

        int CountBuilt(int country)
        {
            int sum = 0;
            for (int k = 0; k < Balance.ProjectCount; k++) if (HasBuilt(country, (Project)k)) sum++;
            return sum;
        }

        /// <summary>The first work that is still missing, finished or not; -1 when all stand.</summary>
        public int NextProject(int country)
        {
            for (int k = 0; k < Balance.ProjectCount; k++) if (!HasBuilt(country, (Project)k)) return k;
            return -1;
        }

        /// <summary>The work that stands or grows in this city, or -1.</summary>
        public int ProjectIn(int province)
        {
            for (int k = 0; k < Balance.ProjectCount; k++) if (sites[owner[province], k] == province) return k;
            return -1;
        }

        /// <summary>A work is growing in this city.</summary>
        public bool IsSite(int province) => ProjectIn(province) is >= 0 and var k && !HasBuilt(owner[province], (Project)k);

        /// <summary>Everybody hears of a space base and of whatever is finished, because it counts; of other sites only friends and enemies know.</summary>
        public bool KnowsProject(int viewer, int country, Project k) => k == Project.Space || Knows(viewer, country) || HasBuilt(country, k);

        /// <summary>Game seconds until the rocket of this country starts, or -1 while it builds none.</summary>
        public double LaunchLeft(int country) => works[country].Active && works[country].what == (int)Project.Space ? Math.Max(0, works[country].end - Time) : -1;

        /// <summary>Its satellite is up: no country is in the dark for it.</summary>
        public bool Launched(int country) => HasBuilt(country, Project.Space);

        /// <summary>Own cities whose industry has reached the last level.</summary>
        public int GrownCities(int country)
        {
            int sum = 0;
            for (int p = 0; p < owner.Length; p++) if (owner[p] == country && levels[p, (int)Building.Industry] >= Balance.MaxLevel) sum++;
            return sum;
        }

        /// <summary>Starts the next work in this city.</summary>
        public CommandResult StartProject(int country, int province)
        {
            if (!HasProjects || !Valid(country, province) || fallen[country]) return CommandResult.Invalid;
            if (owner[province] != country || IsOccupied(province)) return CommandResult.NotYours;
            int next = NextProject(country);
            if (next < 0) return CommandResult.AlreadySo;
            if (works[country].Active) return CommandResult.Busy;
            if (GrownCities(country) < Balance.ProjectCities) return CommandResult.NotGrown;
            if (levels[province, (int)Building.Industry] < Balance.MaxLevel) return CommandResult.NeedsBuilding;
            if (ProjectIn(province) >= 0) return CommandResult.SiteTaken;
            if (next == (int)Project.Port && !HasHarbour(province)) return CommandResult.NoCoast;
            var cost = Balance.Of((Project)next);
            if (!CanAfford(country, cost)) return CommandResult.TooExpensive;
            if (rehearsing) return CommandResult.Ok;
            Pay(country, cost);
            sites[country, next] = province;
            heldUp[country] = 0;
            works[country] = Begin(next, cost.hours, Job.Project, country, 0);
            ProjectStarted?.Invoke(country, (Project)next, province);
            ProvinceChanged?.Invoke(province);
            return CommandResult.Ok;
        }

        void FinishProject(int country)
        {
            var k = (Project)works[country].what;
            works[country] = default;
            UpdateIncome();
            ProjectFinished?.Invoke(country, k, sites[country, (int)k]);
            ProvinceChanged?.Invoke(sites[country, (int)k]);
            if (!Endless && PointsOf(country) >= Balance.VictoryProvinces) Win(country);
        }

        void LoseProject(int province, int loser)
        {
            for (int k = 0; k < Balance.ProjectCount; k++)
            {
                if (sites[loser, k] != province) continue;
                if (works[loser].Active && works[loser].what == k) works[loser] = default;
                sites[loser, k] = -1;
                ProjectLost?.Invoke(loser, (Project)k, province);
            }
        }

        /// <summary>Game seconds by which so many planes would hold up the work there: all raids together at most double its time.</summary>
        double Delay(int province, int planes)
        {
            if (!IsSite(province)) return 0;
            int c = owner[province];
            return Math.Max(0, Math.Min(planes * Balance.DelayPerPlane * Hour, Balance.Of((Project)works[c].what).hours * Hour - heldUp[c]));
        }

        void HoldUp(int province, int planes)
        {
            double more = Delay(province, planes);
            if (more <= 0) return;
            int c = owner[province];
            heldUp[c] += more;
            works[c].end += more;
            Schedule(new Scheduled { at = works[c].end, job = Job.Project, province = c });
        }

        /// <summary>How much more money a country makes thanks to its works.</summary>
        double Boom(int country)
        {
            double sum = 1;
            if (HasBuilt(country, Project.Reactor)) sum += Balance.ProjectGain;
            if (HasBuilt(country, Project.Port)) sum += Balance.ProjectGain;
            return sum;
        }

        void SyncProjects(Archive s)
        {
            s.All(sites);
            Sync(s, works);
            s.All(heldUp);
        }

        /// <param name="open">Whether the other works are known, too.</param>
        void ShowProjects(Archive s, int c, bool open)
        {
            bool space = works[c].Active && works[c].what == (int)Project.Space;
            for (int k = 0; k < Balance.ProjectCount; k++) sites[c, k] = s.Int(open || k == (int)Project.Space || HasBuilt(c, (Project)k) ? sites[c, k] : -1);
            works[c] = Show(s, open || space ? works[c] : default);
        }
    }
}
