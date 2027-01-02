using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>A question from one country to another: peace while at war, an alliance while at peace.</summary>
    public readonly struct Offer
    {
        public readonly int from, to;
        public readonly Relation wants;
        /// <summary>Game time at which it lapses unanswered.</summary>
        public readonly double until;

        public Offer(int from, int to, Relation wants, double until)
        {
            this.from = from;
            this.to = to;
            this.wants = wants;
            this.until = until;
        }
    }

    /// <summary>War and breaking an alliance take one side, peace and alliances take both. Also decides who is out and who has won.</summary>
    public sealed partial class World
    {
        public const double OfferTime = Day;

        readonly List<Offer> offers = new List<Offer>();
        bool[] fallen;

        public event Action<Offer> OfferMade;
        /// <summary>The other side said yes (true) or no.</summary>
        public event Action<Offer, bool> OfferAnswered;
        /// <summary>An offer came, was answered, lapsed or lost its point.</summary>
        public event Action OffersChanged;
        /// <summary>The country lost its last province and is out.</summary>
        public event Action<int> CountryFell;
        public event Action<int> MatchWon;

        public IReadOnlyList<Offer> Offers => offers;
        /// <summary>The country that won, or -1 while the match is on. After that nothing moves any more.</summary>
        /// <summary>Set while the match stands still because somebody won.</summary>
        public int Winner { get; private set; } = -1;
        /// <summary>Who won before the match went on without an end.</summary>
        public int Champion { get; private set; } = -1;
        /// <summary>The match has been won and goes on for its own sake; nobody can win it again.</summary>
        public bool Endless => Champion >= 0;
        public bool HasFallen(int country) => fallen[country];

        public bool HasOffer(int from, int to) => offers.Exists(o => o.from == from && o.to == to);

        public CommandResult DeclareWar(int country, int on)
        {
            if (ValidPair(country, on) && Fixed(country, on)) return CommandResult.Invalid;
            if (ValidPair(country, on) && OathLeft(country) > 0 && relations[country, on] == Relation.Peace) return CommandResult.OathInTheWay;
            var done = SetRelation(country, on, Relation.War);
            if (done == CommandResult.Ok && !rehearsing) CountWar(country, on);
            return done;
        }

        public CommandResult BreakAlliance(int country, int ally)
        {
            if (!ValidPair(country, ally) || Fixed(country, ally)) return CommandResult.Invalid;
            if (relations[country, ally] != Relation.Alliance) return CommandResult.Invalid;
            return Friends ? LeavePact(country) : SetRelation(country, ally, Relation.Peace);
        }

        /// <summary>Asks for peace or an alliance. If the other side already asked for the same, that settles it.</summary>
        public CommandResult Propose(int from, int to, Relation wants)
        {
            if (!ValidPair(from, to) || wants == Relation.War || Fixed(from, to)) return CommandResult.Invalid;
            if (from == to) return CommandResult.SameCountry;
            var now = relations[from, to];
            if (now == wants) return CommandResult.AlreadySo;
            if (now == Relation.Alliance) return CommandResult.AllianceInTheWay;
            if (now == Relation.War && wants == Relation.Alliance) return CommandResult.WarInTheWay;
            if (HasOffer(to, from)) return Answer(from, to, true);
            if (HasOffer(from, to)) return CommandResult.AlreadySo;
            var can = wants == Relation.Alliance ? CanAlly(from, to) : CommandResult.Ok;
            if (can != CommandResult.Ok || rehearsing) return can;
            var offer = new Offer(from, to, wants, Time + OfferTime);
            offers.Add(offer);
            Schedule(new Scheduled { at = offer.until, job = Job.Lapse });
            OfferMade?.Invoke(offer);
            OffersChanged?.Invoke();
            return CommandResult.Ok;
        }

        public CommandResult Answer(int country, int from, bool accept)
        {
            int i = offers.FindIndex(o => o.from == from && o.to == country);
            if (i < 0 || Winner >= 0) return CommandResult.Invalid;
            var offer = offers[i];
            // Either side may have found other allies since the question was asked.
            var can = accept && offer.wants == Relation.Alliance ? CanAlly(from, country) : CommandResult.Ok;
            if (rehearsing) return can;
            offers.RemoveAt(i);
            accept &= can == CommandResult.Ok;
            OfferAnswered?.Invoke(offer, accept);
            if (accept && offer.wants == Relation.Alliance && Friends) Ally(from, country);
            else if (accept) SetRelation(from, country, offer.wants);
            OffersChanged?.Invoke();
            return can;
        }

        bool ValidPair(int a, int b) => Winner < 0 && a >= 0 && b >= 0 && a < CountryCount && b < CountryCount && !fallen[a] && !fallen[b];

        void DropOffers(Predicate<Offer> which)
        {
            if (offers.RemoveAll(which) > 0) OffersChanged?.Invoke();
        }

        /// <summary>After a province changed hands: did somebody win, did somebody lose everything?</summary>
        void Judge(int province, int loser, int taker)
        {
            if (Plan != null) JudgePlan(province, loser, taker);
            else if (!Endless && PointsOf(taker) >= Balance.VictoryProvinces)
                Win(taker);
            // On its own turn, so that the army that took the last province finishes its step first.
            else if (CountProvinces(loser) == 0) Schedule(new Scheduled { at = Time, job = Job.Fall, province = loser });
        }

        void Win(int country)
        {
            Winner = country;
            MatchWon?.Invoke(country);
        }

        /// <summary>Lets a won match go on, without a goal or a time limit.</summary>
        public void Resume()
        {
            if (Winner < 0) return;
            Champion = Winner;
            Winner = -1;
            // The province that won the match may have been somebody's last.
            for (int c = 0; c < CountryCount; c++)
                if (!fallen[c] && CountProvinces(c) == 0) Schedule(new Scheduled { at = Time, job = Job.Fall, province = c });
        }

        /// <summary>Game seconds until the largest country wins.</summary>
        public double MatchLeft => Math.Max(0, EndsAt - Time);
        /// <summary>Game time after which the match is decided.</summary>
        public double EndsAt => Plan?.Length ?? Balance.MatchLength;

        /// <summary>The country with the most points, see <see cref="PointsOf"/>; among equals the one that earns more money.</summary>
        int Largest()
        {
            int best = 0;
            for (int c = 1; c < CountryCount; c++) if (Larger(c, best)) best = c;
            return best;
        }

        bool Larger(int c, int best)
        {
            int more = PointsOf(c) - PointsOf(best);
            return more > 0 || more == 0 && IncomeOf(c, Resource.Money) > IncomeOf(best, Resource.Money);
        }

        /// <param name="taker">Who took the last province, or the capital where that decides.</param>
        void Fall(int country, int taker)
        {
            if (fallen[country] || CountProvinces(country) > 0 && Plan?.Total != true) return;
            fallen[country] = true;
            foreach (var a in new System.Collections.Generic.List<Army>(Forces))
                if (a.Owner == country) Destroy(a);
            foreach (var f in flights.ToArray())
                if (f.Owner == country) Lose(f);
            Inherit(country, taker);
            for (int c = 0; c < CountryCount; c++) relations[c, country] = relations[country, c] = Relation.Peace;
            DropOffers(o => o.from == country || o.to == country);
            DropBids(b => b.from == country || b.to == country);
            WatchTrade();
            ArmiesFollowRelations();
            NoteFall(country);
            CountryFell?.Invoke(country);
            if (Plan != null && Winner < 0) JudgeSurvivors();
        }
    }
}
