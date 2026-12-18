using System.Collections.Immutable;

using BabelRushR.Core.Entity.Behaviors;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Types;

public class RecordTypedEntity(RecordEntityType type) : EntityBase(type.MaxHP)
{
    private readonly ImmutableArray<IEntityBehavior> _behaviors =
        [.. type.Behaviors.Select(static behaviorType => behaviorType.CreateBehavior())];

    public RecordEntityType Type { get; } = type;
    public override RegKey DisplayKey { get; } = type.ID;
    public IReadOnlyList<IEntityBehavior> Behaviors => _behaviors;

    protected override void DoUpdate(double delta)
    {
        foreach (var behavior in _behaviors)
        {
            if (!IsAlive) break;
            behavior.Update(this, delta);
        }
    }
}