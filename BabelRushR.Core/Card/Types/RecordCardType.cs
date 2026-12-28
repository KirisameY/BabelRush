using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

public record RecordCardType(
    RegKey ID,
    int Cost,
    ImmutableArray<(IEntityActionType Type, int Value)> Actions,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];
    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    public ICard CreateCard() => new RecordTypedCard(this);
}

[TomlDerivedType<ICardType>]
public record DelayedRecordCardType(
    RegKey ID,
    int Cost,
    ImmutableList<EntityActionEntry>? Actions = null,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableList<EntityActionEntry> Actions { get; } = Actions ?? [];
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];

    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    private RecordCardType FinalType => field ??= new(
        ID,
        Cost,
        [.. Actions.Select(entry => (EntityActionType.Registry[entry.Type], entry.Value))],
        Tags);

    public ICard CreateCard() => new RecordTypedCard(FinalType);
}