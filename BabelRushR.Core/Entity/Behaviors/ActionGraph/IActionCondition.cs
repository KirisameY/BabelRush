using System.Collections.Immutable;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlPolymorphic]
[TomlDerivedType(typeof(HpBelowCondition), "hp_below")]
[TomlDerivedType(typeof(AllActionCondition), "all")]
[TomlDerivedType(typeof(AnyActionCondition), "any")]
[TomlDerivedType(typeof(NotActionCondition), "not")]
public interface IActionCondition
{
    bool Evaluate(ActionGraphContext ctx);
}

public sealed record HpBelowCondition(double? Ratio = null, int? Value = null) : IActionCondition
{
    public bool Evaluate(ActionGraphContext ctx)
    {
        var health = ctx.Entity.Health;
        if (Value is { } v && health.HP >= v) return false;
        if (Ratio is { } r && (health.MaxHP.Value <= 0 || health.HP / (double)health.MaxHP.Value >= r)) return false;
        return Value is not null || Ratio is not null;
    }
}

public sealed record AllActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphContext ctx) => Conditions.All(c => c.Evaluate(ctx));
}

public sealed record AnyActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphContext ctx) => Conditions.Any(c => c.Evaluate(ctx));
}

public sealed record NotActionCondition(IActionCondition Condition) : IActionCondition
{
    public bool Evaluate(ActionGraphContext ctx) => !Condition.Evaluate(ctx);
}
