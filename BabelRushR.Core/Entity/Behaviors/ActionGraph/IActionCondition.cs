using System.Collections.Immutable;

using BabelRushR.Core.Battle;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlPolymorphic]
[TomlDerivedType(typeof(HpBelowCondition), "hp_below")]
[TomlDerivedType(typeof(HpAboveCondition), "hp_above")]
[TomlDerivedType(typeof(HasShieldCondition), "has_shield")]
[TomlDerivedType(typeof(ShieldBelowCondition), "shield_below")]
[TomlDerivedType(typeof(BlockBelowCondition), "block_below")]
[TomlDerivedType(typeof(AlliesCountCondition), "allies_count")]
[TomlDerivedType(typeof(EnemiesCountCondition), "enemies_count")]
[TomlDerivedType(typeof(BattleTimeCondition), "battle_time")]
[TomlDerivedType(typeof(ActionCountCondition), "action_count")]
[TomlDerivedType(typeof(DistanceToTargetCondition), "distance_to_target")]
[TomlDerivedType(typeof(AllActionCondition), "all")]
[TomlDerivedType(typeof(AnyActionCondition), "any")]
[TomlDerivedType(typeof(NotActionCondition), "not")]
public interface IActionCondition
{
    bool Evaluate(ActionGraphEvalContext ctx);
}

public sealed record HpBelowCondition(double? Ratio = null, int? Value = null) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx)
    {
        var health = ctx.Entity.Health;
        if (Value is { } v && health.HP >= v) return false;
        if (Ratio is { } r && (health.MaxHP.Value <= 0 || health.HP / (double)health.MaxHP.Value >= r)) return false;
        return Value is not null || Ratio is not null;
    }
}

public sealed record HpAboveCondition(double? Ratio = null, int? Value = null) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx)
    {
        var health = ctx.Entity.Health;
        if (Value is { } v && health.HP <= v) return false;
        if (Ratio is { } r && (health.MaxHP.Value <= 0 || health.HP / (double)health.MaxHP.Value <= r)) return false;
        return Value is not null || Ratio is not null;
    }
}

public sealed record HasShieldCondition(int Min = 1) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => ctx.Entity.Health.Shield >= Min;
}

public sealed record ShieldBelowCondition(int Value = 1) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => ctx.Entity.Health.Shield < Value;
}

public sealed record BlockBelowCondition(int Value = 1) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => ctx.Entity.Health.Block < Value;
}

public sealed record AlliesCountCondition(int? Min = null, int? Max = null) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx)
    {
        var side = ctx.GamePlay.Battle.GetSideOf(ctx.Entity);
        var count = ctx.GamePlay.Battle.GetSideEntities(side)?.Count ?? 0;
        return (Min is null || count >= Min) && (Max is null || count <= Max);
    }
}

public sealed record EnemiesCountCondition(int? Min = null, int? Max = null) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx)
    {
        var side = ctx.GamePlay.Battle.GetSideOf(ctx.Entity);
        var count = ctx.GamePlay.Battle.GetSideEntities(side.Opponent)?.Count ?? 0;
        return (Min is null || count >= Min) && (Max is null || count <= Max);
    }
}

public sealed record BattleTimeCondition(double Min) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => ctx.BattleElapsed >= Min;
}

public sealed record ActionCountCondition(int Min) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => ctx.ActionCount >= Min;
}

public sealed record DistanceToTargetCondition(double? Min = null, double? Max = null) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx)
    {
        if (ctx.FindNearestOpponent() is not { } target) return false;
        var distance = Math.Abs(target.Position - ctx.Entity.Position);
        return (Min is null || distance >= Min) && (Max is null || distance <= Max);
    }
}

public sealed record AllActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphEvalContext ctx) => Conditions.All(c => c.Evaluate(ctx));
}

public sealed record AnyActionCondition(ImmutableList<IActionCondition>? Conditions = null) : IActionCondition
{
    public ImmutableList<IActionCondition> Conditions { get; init; } = Conditions ?? [];

    public bool Evaluate(ActionGraphEvalContext ctx) => Conditions.Any(c => c.Evaluate(ctx));
}

public sealed record NotActionCondition(IActionCondition Condition) : IActionCondition
{
    public bool Evaluate(ActionGraphEvalContext ctx) => !Condition.Evaluate(ctx);
}
