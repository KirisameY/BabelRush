using BabelRushR.Core.Entity.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity;

public abstract class TypedEntityExpression : IEntityExpression
{
    protected abstract IEntityType EntityType { get; }
    public IEnumerable<EntityPlacement> CreateEntities() => [new(EntityType.CreateEntity(), 0)];
}

public sealed class RecordTypedEntityExpression(IEntityType type) : TypedEntityExpression
{
    protected override IEntityType EntityType => type;
}

public sealed class DelayedRecordTypedEntityExpression(RegKey typeID) : TypedEntityExpression
{
    protected override IEntityType EntityType => Types.EntityType.Registry[typeID];
}