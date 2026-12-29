using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity;

public abstract record TypedEntityExpression : IEntityExpression
{
    protected abstract IEntityType EntityType { get; }
    public IEnumerable<EntityPlacement> CreateEntities() => [new(EntityType.CreateEntity(), 0)];
}

public sealed record RecordTypedEntityExpression(IEntityType Type) : TypedEntityExpression
{
    protected override IEntityType EntityType => Type;
}

[TomlDerivedType<ISceneObjectExpression>("core", "entity.id")]
[TomlDerivedType<IEntityExpression>("core", "id")]
public sealed record DelayedRecordTypedEntityExpression(RegKey Id) : TypedEntityExpression
{
    protected override IEntityType EntityType => field ??= Types.EntityType.Registry[Id];
}