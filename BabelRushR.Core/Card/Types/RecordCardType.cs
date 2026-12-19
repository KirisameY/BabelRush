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

    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableHashSet<RegKey> Tags { get; init; } = [];
    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    private RecordCardType FinalType => field ??= new(
        ID,
        Cost,
        [.. Actions.Select(entry => (EntityActionType.Registry[entry.Type], entry.Value))],
        Tags);

    public ICard CreateCard() => new RecordTypedCard(FinalType);
}