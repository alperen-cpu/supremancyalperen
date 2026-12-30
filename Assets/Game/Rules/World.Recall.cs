namespace Game.Rules
{
    /// <summary>Whoever is under way may be called back: armies and fleets to where they set out, planes to their base.</summary>
    public sealed partial class World
    {
        /// <summary>Whether it is out on an order it can still be called back from.</summary>
        public bool MayRecall(Army a)
        {
            if (a == null || !a.alive || a.retiring || Winner >= 0) return false;
            if (a.IsFleet) return a.UnderWay && Far(a.course[a.course.Count - 2], a.course[a.course.Count - 1], a.leftX, a.leftY) >= 1;
            // Storming a place counts as being out, too.
            if (!a.OnRoad) return a.Battle != null && IsAttacking(a);
            return a.Target != a.left;
        }

        public bool MayRecall(Flight f) => f != null && f.alive && f.Phase == FlightPhase.Out && Winner < 0;

        /// <summary>Sends an army or fleet back. Out of a battle it falls back like with any other order, one more round of enemy fire included.</summary>
        public CommandResult Recall(int country, Army a, out Army moved)
        {
            moved = a;
            if (a == null || !a.alive) return CommandResult.Invalid;
            if (a.Owner != country) return CommandResult.NotYours;
            if (!MayRecall(a)) return CommandResult.AlreadySo;
            if (a.IsFleet) return Sail(country, a, a.leftX, a.leftY, 0, out moved);
            int home = HomeOf(a);
            return home < 0 ? CommandResult.NoPath : Move(country, a, home, null, out moved);
        }

        /// <summary>Where it set out, or the nearest friendly province when that has been lost; -1 for none.</summary>
        int HomeOf(Army a)
        {
            bool Friendly(int p) => owner[p] == a.Owner || relations[owner[p], a.Owner] == Relation.Alliance;
            if (Friendly(a.left) && (a.OnRoad || a.From != a.left) && Route(a, p => p == a.left, p => CanEnter(a.Owner, p)) != null) return a.left;
            var way = Route(a, Friendly, p => CanEnter(a.Owner, p));
            return way == null ? -1 : way[way.Count - 1];
        }

        /// <summary>Planes turn round where they are, bombs still on board, and rearm at home as after any flight.</summary>
        public CommandResult Recall(int country, Flight f)
        {
            if (f == null || !f.alive) return CommandResult.Invalid;
            if (f.Owner != country) return CommandResult.NotYours;
            if (!MayRecall(f)) return CommandResult.AlreadySo;
            if (rehearsing) return CommandResult.Ok;
            var (x, y) = f.Target is { alive: true } ? PointOf(f.Target) : (f.X, f.Y);
            double done = ProgressOf(f);
            // Whoever calls back planes that rose by themselves does not want that army struck.
            if (f.Guards && f.Target != null && !spared.Contains((country, f.Target.Id))) spared.Add((country, f.Target.Id));
            f.X = specs[f.Base].x + (x - specs[f.Base].x) * done;
            f.Y = specs[f.Base].y + (y - specs[f.Base].y) * done;
            Fly(f, FlightPhase.Back, Kilometres(f.Base, f.X, f.Y) / Balance.Speed(Unit.Plane));
            return CommandResult.Ok;
        }

        /// <summary>The order that calls these planes back; it names them by their number.</summary>
        public Command RecallOf(Flight f) => Command.Recall(f.Owner, 0, Mark(ref f.mark));

        Flight FlightOf(int mark)
        {
            if (mark > 0) foreach (var f in flights) if (f.mark == mark) return f;
            return null;
        }
    }
}
