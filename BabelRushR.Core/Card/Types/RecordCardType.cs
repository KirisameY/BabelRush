using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.EntityAction;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

public record RecordCardType(
    RegKey ID,
    int Cost,
    ImmutableArray<IEntityActionExpression> Actions,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];
    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    public ICard CreateCard() => new RecordTypedCard(this);
}

[TomlDerivedType<ICardType>("core", "record")]
public record DelayedRecordCardType(
    RegKey ID,
    int Cost,
    ImmutableList<IEntityActionExpression>? Actions = null,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableList<IEntityActionExpression> Actions { get; } = Actions ?? [];
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];

    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    private RecordCardType FinalType => field ??= new(
        ID,
        Cost,
        [.. Actions.Select(static action => action is DelayedRecordTypedEntityActionExpression delayed
            ? delayed.Resolve()
            : action)],
        Tags);

    public ICard CreateCard() => new RecordTypedCard(FinalType);
}