using System;

namespace Game.Rules
{
    /// <summary>Sent over the network and kept in files: never change the order.</summary>
    public enum CommandKind { Build, Train, Research, Choose, Assign, Move, Sail, Strike, Transfer, War, Break, Propose, Answer, StandIn, GiveBack, Recall, Wreck, Incite, Project, Renew, Trade, AnswerTrade, EndTrade }

    /// <summary>
    /// One order as plain numbers, so that it can travel to a server and be carried out at the same moment everywhere.
    /// Armies and fleets are named by their number, generals by their kind.
    /// </summary>
    [Serializable]
    public sealed class Command
    {
        public int kind, country, a, b, c;
        /// <summary>For marches: how many of each unit go. Empty for all.</summary>
        public int[] units;

        public CommandKind Kind => (CommandKind)kind;
        /// <summary>Only the server gives these.</summary>
        public bool FromServer => Kind == CommandKind.StandIn || Kind == CommandKind.GiveBack;

        static Command Of(CommandKind kind, int country, int a = 0, int b = 0, int c = 0, int[] units = null) =>
            new Command { kind = (int)kind, country = country, a = a, b = b, c = c, units = units == null ? null : (int[])units.Clone() };

        public static Command Build(int country, int province, Building b) => Of(CommandKind.Build, country, province, (int)b);
        public static Command Train(int country, int province, Unit u) => Of(CommandKind.Train, country, province, (int)u);
        public static Command Research(int country, Tech t) => Of(CommandKind.Research, country, (int)t);
        public static Command Choose(int country, GeneralKind kind) => Of(CommandKind.Choose, country, (int)kind);
        public static Command Assign(int country, General g, Army army) => Of(CommandKind.Assign, country, (int)g.Kind, army.Id);
        public static Command Move(int country, Army army, int target, int[] send) => Of(CommandKind.Move, country, army.Id, target, 0, send);
        /// <summary>The place in kilometres is kept to ten metres.</summary>
        public static Command Sail(int country, Army fleet, double x, double y, int count) => Of(CommandKind.Sail, country, fleet.Id, (int)Math.Round(x * 100), (int)Math.Round(y * 100), new[] { count });
        public static Command Strike(int country, int from, Army target, int count) => Of(CommandKind.Strike, country, from, target.Id, count);
        public static Command Wreck(int country, int from, int province, int count) => Of(CommandKind.Wreck, country, from, province, count);
        public static Command Incite(int country, int province) => Of(CommandKind.Incite, country, province);
        public static Command Project(int country, int province) => Of(CommandKind.Project, country, province);
        public static Command Trade(int country, int city) => Of(CommandKind.Trade, country, city);
        public static Command AnswerTrade(int country, int from, bool accept) => Of(CommandKind.AnswerTrade, country, from, accept ? 1 : 0);
        public static Command EndTrade(int country, int other) => Of(CommandKind.EndTrade, country, other);
        public static Command Renew(int country) => Of(CommandKind.Renew, country);
        public static Command Transfer(int country, int from, int to, int count) => Of(CommandKind.Transfer, country, from, to, count);
        /// <param name="force">Number of an army or fleet; for planes see <see cref="World.RecallOf"/>.</param>
        public static Command Recall(int country, int force, int flight = 0) => Of(CommandKind.Recall, country, force, flight);
        public static Command War(int country, int on) => Of(CommandKind.War, country, on);
        public static Command Break(int country, int ally) => Of(CommandKind.Break, country, ally);
        public static Command Propose(int country, int to, Relation wants) => Of(CommandKind.Propose, country, to, (int)wants);
        public static Command Answer(int country, int from, bool accept) => Of(CommandKind.Answer, country, from, accept ? 1 : 0);
        /// <summary>A computer looks after the country of somebody who stayed away, and gives it back.</summary>
        public static Command StandIn(int country) => Of(CommandKind.StandIn, country);
        public static Command GiveBack(int country) => Of(CommandKind.GiveBack, country);
    }

    public sealed partial class World
    {
        /// <summary>Set while an order is only tried: every command then stops after its checks.</summary>
        bool rehearsing;

        /// <summary>What an order would be answered; nothing changes.</summary>
        public CommandResult Try(Command c)
        {
            rehearsing = true;
            try
            {
                return Do(c, out _);
            }
            finally
            {
                rehearsing = false;
            }
        }

        public CommandResult Do(Command c) => Do(c, out _);

        /// <param name="moved">The army or fleet that carries out a march; null for other orders.</param>
        public CommandResult Do(Command c, out Army moved)
        {
            moved = null;
            // It may come from a stranger, so every number is checked before it is used.
            if (c == null || c.country < 0 || c.country >= CountryCount) return CommandResult.Invalid;
            switch (c.Kind)
            {
                case CommandKind.Build: return Known(c.b, Balance.BuildingCount) ? Build(c.country, c.a, (Building)c.b) : CommandResult.Invalid;
                case CommandKind.Train: return Known(c.b, Balance.UnitCount) ? Train(c.country, c.a, (Unit)c.b) : CommandResult.Invalid;
                case CommandKind.Research: return Known(c.a, Balance.Techs.Length) ? Research(c.country, (Tech)c.a) : CommandResult.Invalid;
                case CommandKind.Choose: return Choose(c.country, (GeneralKind)c.a);
                case CommandKind.Assign: return Assign(c.country, generals.Find(g => g.Owner == c.country && (int)g.Kind == c.a), ForceOf(c.b));
                case CommandKind.Move:
                    var send = c.units == null || c.units.Length == 0 ? null : c.units;
                    if (send != null && send.Length != Balance.UnitCount) return CommandResult.Invalid;
                    return Move(c.country, ForceOf(c.a), c.b, send, out moved);
                case CommandKind.Sail: return Sail(c.country, ForceOf(c.a), c.b / 100.0, c.c / 100.0, c.units != null && c.units.Length > 0 ? c.units[0] : 0, out moved);
                case CommandKind.Strike: return Strike(c.country, c.a, ForceOf(c.b), c.c);
                case CommandKind.Wreck: return Wreck(c.country, c.a, c.b, c.c);
                case CommandKind.Incite: return Incite(c.country, c.a);
                case CommandKind.Project: return StartProject(c.country, c.a);
                case CommandKind.Trade: return Trade(c.country, c.a);
                case CommandKind.AnswerTrade: return AnswerTrade(c.country, c.a, c.b != 0);
                case CommandKind.EndTrade: return EndTrade(c.country, c.a);
                case CommandKind.Renew: return Renew(c.country);
                case CommandKind.Transfer: return Transfer(c.country, c.a, c.b, c.c);
                case CommandKind.Recall: return c.b == 0 ? Recall(c.country, ForceOf(c.a), out moved) : Recall(c.country, FlightOf(c.b));
                case CommandKind.War: return DeclareWar(c.country, c.a);
                case CommandKind.Break: return BreakAlliance(c.country, c.a);
                case CommandKind.Propose: return c.b == (int)Relation.Peace || c.b == (int)Relation.Alliance ? Propose(c.country, c.a, (Relation)c.b) : CommandResult.Invalid;
                case CommandKind.Answer: return Answer(c.country, c.a, c.b != 0);
                default: return CommandResult.Invalid;
            }
        }

        static bool Known(int value, int count) => value >= 0 && value < count;

        /// <summary>The army or fleet with this number, or null.</summary>
        public Army ForceOf(int id)
        {
            foreach (var a in Forces) if (a.Id == id) return a;
            return null;
        }
    }
}
