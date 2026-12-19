using System.Collections.Immutable;

using BabelRushR.Core.EntityAction;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public sealed record ActionGraphNodeDefinition(
    string Id,
    double Duration,
    EntityActionEntry Action,
    IActionTransition Next,
    ImmutableList<NodeInterruptRule>? Interrupts = null,
    bool Interruptible = true)
{
    public ImmutableList<NodeInterruptRule> Interrupts { get; init; } = Interrupts ?? [];
}
