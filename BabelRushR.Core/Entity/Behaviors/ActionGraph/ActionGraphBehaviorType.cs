using System.Collections.Immutable;

using BabelRushR.Core.Entity.Behaviors.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public sealed record ActionGraphBehaviorType(
    RegKey ID,
    string Entry,
    ImmutableList<ActionGraphNodeDefinition>? Nodes = null,
    ImmutableList<GlobalInterruptRule>? Interrupts = null,
    bool OnlyInBattle = true,
    bool ResetOnLeaveBattle = true) : IEntityBehaviorType
{
    public ImmutableList<ActionGraphNodeDefinition> Nodes { get; init; } = Nodes ?? [];
    public ImmutableList<GlobalInterruptRule> Interrupts { get; init; } = Interrupts ?? [];

    private BakedActionGraph? _baked;

    private BakedActionGraph Baked
    {
        get
        {
            // record with 会浅拷贝私有字段，用 Source 引用一致性避免复用旧图的烘焙结果。
            if (_baked is null || !ReferenceEquals(_baked.Source, this))
                _baked = BakedActionGraph.Bake(this);
            return _baked;
        }
    }

    public IEntityBehavior CreateBehavior() => new ActionGraphBehavior(Baked);
}
