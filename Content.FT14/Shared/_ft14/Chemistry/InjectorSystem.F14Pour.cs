// #Cythisiax Added - lets the fork's one-mode syringes empty into a container, as they did on the old server.
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Prototypes;

namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class InjectorSystem
{
    /// <summary>
    /// A dynamic injector normally only draws from containers. When it can't draw, because it is full or the container
    /// has nothing in it, it pours into the container instead.
    /// </summary>
    private bool F14PoursInto(Entity<InjectorComponent> injector, EntityUid target, InjectorModePrototype mode)
    {
        if (mode.Behavior != InjectorBehavior.Dynamic)
            return false;

        if (!_solutionContainer.ResolveSolution(injector.Owner, injector.Comp.SolutionName, ref injector.Comp.Solution, out var held)
            || held.Volume == 0)
            return false;

        if (!_solutionContainer.TryGetInjectableSolution(target, out _, out _)
            && !_solutionContainer.TryGetRefillableSolution(target, out _, out _))
            return false;

        return held.AvailableVolume == 0
               || !_solutionContainer.TryGetDrawableSolution(target, out _, out var inside)
               || inside.Volume == 0;
    }
}
