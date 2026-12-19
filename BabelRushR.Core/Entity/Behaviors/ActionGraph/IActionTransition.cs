using System.Collections.Immutable;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlPolymorphic]
[TomlDerivedType(typeof(FixedActionTransition), "fixed")]
[TomlDerivedType(typeof(WeightedRandomActionTransition), "weighted_random")]
[TomlDerivedType(typeof(ConditionalActionTransition), "conditional")]
[TomlDerivedType(typeof(StopActionTransition), "stop")]
public interface IActionTransition
{
    string? SelectNext(ActionGraphContext ctx);

    IEnumerable<string> ReferencedNodeIds { get; }
}

public sealed record FixedActionTransition(string Target) : IActionTransition
{
    public string SelectNext(ActionGraphContext ctx) => Target;

    public IEnumerable<string> ReferencedNodeIds => [Target];
}

public readonly record struct WeightedTransitionChoice(string Target, double Weight);

public sealed record WeightedRandomActionTransition(
    ImmutableList<WeightedTransitionChoice>? Choices = null,
    int? MaxConsecutive = null,
    bool NoRepeat = false) : IActionTransition
{
    public ImmutableList<WeightedTransitionChoice> Choices { get; init; } = Choices ?? [];

    public string? SelectNext(ActionGraphContext ctx)
    {
        if (Choices.Count == 0) return null;

        var maxAllowed = NoRepeat ? 1 : MaxConsecutive;
        List<WeightedTransitionChoice> candidates =
            maxAllowed is { } limit && ctx.Behavior.ConsecutiveNodeId is { } last && ctx.Behavior.ConsecutiveCount >= limit
                ? [.. Choices.Where(c => !string.Equals(c.Target, last, StringComparison.Ordinal))]
                : [.. Choices];

        // 所有候选都被防重复规则过滤时，安全回退到完整集合。
        if (candidates.Count == 0) candidates = [.. Choices];

        var totalWeight = 0.0;
        foreach (var choice in candidates) totalWeight += choice.Weight;

        var roll = ctx.Randomizer.NextDouble() * totalWeight;
        var cumulative = 0.0;
        foreach (var choice in candidates)
        {
            cumulative += choice.Weight;
            if (roll < cumulative) return choice.Target;
        }
        return candidates[^1].Target;
    }

    public IEnumerable<string> ReferencedNodeIds => Choices.Select(c => c.Target);
}

public sealed record ConditionalTransitionBranch(IActionCondition When, string Target);

public sealed record ConditionalActionTransition(
    ImmutableList<ConditionalTransitionBranch>? Branches = null,
    string? Fallback = null) : IActionTransition
{
    public ImmutableList<ConditionalTransitionBranch> Branches { get; init; } = Branches ?? [];

    public string? SelectNext(ActionGraphContext ctx)
    {
        foreach (var branch in Branches)
        {
            if (branch.When.Evaluate(ctx)) return branch.Target;
        }
        return Fallback;
    }

    public IEnumerable<string> ReferencedNodeIds =>
        Fallback is null ? Branches.Select(b => b.Target) : [.. Branches.Select(b => b.Target), Fallback];
}

public sealed record StopActionTransition : IActionTransition
{
    public string? SelectNext(ActionGraphContext ctx) => null;

    public IEnumerable<string> ReferencedNodeIds => [];
}
