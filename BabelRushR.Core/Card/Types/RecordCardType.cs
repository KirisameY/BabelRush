using System.Collections.Immutable;

using BabelRushR.Core.Card.Features;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.EntityAction;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

public record RecordCardType(
    RegKey ID,
    int Cost,
    ImmutableArray<IEntityActionExpression> Actions = default,
    ImmutableArray<ICardFeatureExpression> Features = default,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableArray<IEntityActionExpression> Actions { get; } = Actions.IsDefault ? [] : Actions;
    public ImmutableArray<ICardFeatureExpression> Features { get; } = Features.IsDefault ? [] : Features;
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];
    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    public ICard CreateCard() => new RecordTypedCard(this);
}

[TomlDerivedType<ICardType>("core", "record")]
public record DelayedRecordCardType(
    RegKey ID,
    int Cost,
    ImmutableList<IEntityActionExpression>? Actions = null,
    ImmutableList<ICardFeatureExpression>? Features = null,
    ImmutableHashSet<RegKey>? Tags = null
) : ICardType
{
    public ImmutableList<IEntityActionExpression> Actions { get; } = Actions ?? [];
    public ImmutableList<ICardFeatureExpression> Features { get; } = Features ?? [];
    public ImmutableHashSet<RegKey> Tags { get; } = Tags ?? [];

    IReadOnlySet<RegKey> ICardType.Tags => Tags;

    private RecordCardType FinalType => field ??= new(ID, Cost, [.. Actions], [.. Features], Tags);

    public ICard CreateCard() => new RecordTypedCard(FinalType);
}