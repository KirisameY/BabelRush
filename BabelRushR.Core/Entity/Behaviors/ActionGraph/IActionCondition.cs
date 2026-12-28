using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlPolymorphicType]
public interface IActionCondition
{
    bool Evaluate(ActionGraphContext ctx);
}

[TomlDerivedType<IActionCondition>("core", "hp_below")]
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

[TomlDerivedType<IActionCondition>("core", "all")]
public sealed record AllActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphContext ctx) => Conditions.All(c => c.Evaluate(ctx));
}

[TomlDerivedType<IActionCondition>("core", "any")]
public sealed record AnyActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphContext ctx) => Conditions.Any(c => c.Evaluate(ctx));
}

[TomlDerivedType<IActionCondition>("core", "not")]
public sealed record NotActionCondition(IActionCondition Condition) : IActionCondition
{
    public bool Evaluate(ActionGraphContext ctx) => !Condition.Evaluate(ctx);
}
