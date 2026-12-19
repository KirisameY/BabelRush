using System.Collections.Immutable;

using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Types;

public record RecordCardType(
    RegKey ID,
    int Cost,
    ImmutableArray<(IEntityActionType Type, int Value)> Actions,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableHashSet<RegKey> Tags { get; init; } = Tags ?? [];
    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    public ICard CreateCard() => new RecordTypedCard(this);
}

public record DelayedRecordCardType(
    RegKey ID,
    int Cost,
    ImmutableList<EntityActionEntry>? Actions = null
) : ICardType
{
    public ImmutableList<EntityActionEntry> Actions { get; } = Actions ?? [];

    // Tomlyn 仅从属性读取 [TomlSingleOrArray]，不能放在主构造位置参数上。
    [TomlSingleOrArray]
    public ImmutableList<RegKey> Tags { get; init; } = [];

    private ImmutableHashSet<RegKey> TagSet => field ??= [.. Tags];
    IReadOnlySet<RegKey> ICardType.Tags => TagSet;

    private RecordCardType FinalType => field ??= new(
        ID,
        Cost,
        [.. Actions.Select(entry => (EntityActionType.Registry[entry.Type], entry.Value))],
        TagSet);

    public ICard CreateCard() => new RecordTypedCard(FinalType);
}