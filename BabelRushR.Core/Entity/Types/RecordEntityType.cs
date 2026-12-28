using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Behaviors.Types;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Types;

public record RecordEntityType(RegKey ID, int MaxHP, params ImmutableList<IEntityBehaviorType> Behaviors) : IEntityType
{
    public IEntity CreateEntity() => new RecordTypedEntity(this);
}

[TomlDerivedType<IEntityType>("core", "record")]
public record DelayedRecordEntityType(RegKey ID, int MaxHP) : IEntityType
{
    [TomlSingleOrArray]
    public ImmutableList<RegKey> Behaviors { get; init; } = [];

    private RecordEntityType FinalType => field ??= new(ID, MaxHP, [.. Behaviors.Select(id => EntityBehaviorType.Registry[id])]);

    public IEntity CreateEntity() => new RecordTypedEntity(FinalType);
}