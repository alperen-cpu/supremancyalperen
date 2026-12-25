using System;

namespace Game.Rules
{
    /// <summary>Whom a computer country makes general and which army it gives them.</summary>
    internal sealed partial class Bot
    {
        /// <summary>A general stays unless another army needs one this many times more.</summary>
        const double WorthMoving = 2.5;
        /// <summary>Armies weaker than this are not worth a general.</summary>
        const double WorthLeading = 3;

        void Appoint()
        {
            if (neutral) return;
            for (var choice = world.CandidatesFor(Country); choice.Count > 0; choice = world.CandidatesFor(Country))
            {
                var best = choice[0];
                double most = -1;
                foreach (var kind in choice)
                {
                    double liking = Liking(kind) * (.8 + .4 * random.NextDouble());
                    if (liking <= most) continue;
                    most = liking;
                    best = kind;
                }
                world.Choose(Country, best);
            }
            foreach (var g in world.GeneralsOf(Country))
            {
                Army best = null;
                double most = g.Army != null ? Need(g.Army, g.Kind) * WorthMoving : g.Goal != null ? double.MaxValue : WorthLeading;
                foreach (var a in world.Armies)
                {
                    if (a.Owner != Country) continue;
                    double need = Need(a, g.Kind);
                    if (need <= most || world.CanAssign(Country, g, a) != CommandResult.Ok) continue;
                    most = need;
                    best = a;
                }
                if (best != null) world.Assign(Country, g, best);
            }
        }

        double Liking(GeneralKind kind) => kind switch
        {
            GeneralKind.Celik => By(1.3, 1.1, .8),
            GeneralKind.Kaya => By(.7, 1, 1.4),
            GeneralKind.Simsek => By(1.1, .9, .7),
            GeneralKind.Barut => By(.7, .9, .9),
            GeneralKind.Poyraz => .5,
            _ => By(.9, 1, 1.1)
        };

        /// <summary>How much such a general would help the army, in infantry units.</summary>
        double Need(Army a, GeneralKind kind) => Power(a) * kind switch
        {
            GeneralKind.Celik => .4 + 1.6 * a.CountOf(Unit.Tank) / a.Size,
            GeneralKind.Barut => .3 + 3 * a.CountOf(Unit.Artillery) / (double)a.Size,
            GeneralKind.Kaya => world.OwnerOf(a.From) == Country && Threat(a.From) > 0 ? 1.5 : 1,
            _ => 1
        };
    }
}
