using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Behaviors.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlDerivedType<IEntityBehaviorType>("core", "action_graph")]
public sealed record ActionGraphBehaviorType(
    RegKey ID,
    string Entry,
    ImmutableList<ActionGraphNodeDefinition>? Nodes = null,
    ImmutableList<GlobalInterruptRule>? Interrupts = null) : IEntityBehaviorType
{
    public ImmutableList<ActionGraphNodeDefinition> Nodes { get; init; } = Nodes ?? [];
    public ImmutableList<GlobalInterruptRule> Interrupts { get; init; } = Interrupts ?? [];

    private BakedActionGraph Baked
    {
        get
        {
            // record with 会浅拷贝私有字段，用 Source 引用一致性避免复用旧图的烘焙结果。
            if (field is null || !ReferenceEquals(field.Source, this))
                field = BakedActionGraph.Bake(this);
            return field;
        }
    }

    public IEntityBehavior CreateBehavior() => new ActionGraphBehavior(Baked);
}
