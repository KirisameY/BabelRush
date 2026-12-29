using BabelRushR.Core.Card.Features.Types;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Features;

public abstract record TypedCardFeatureExpression(int Value = 0) : ICardFeatureExpression
{
    protected abstract ICardFeatureType FeatureType { get; }

    public ICardFeature CreateFeature() => FeatureType.CreateFeature(Value);
}

public sealed record RecordTypedCardFeatureExpression(ICardFeatureType Type, int Value = 0)
    : TypedCardFeatureExpression(Value)
{
    protected override ICardFeatureType FeatureType => Type;
}

[TomlDerivedType<ICardFeatureExpression>("core", "id")]
public sealed record DelayedRecordTypedCardFeatureExpression(RegKey Id, int Value = 0)
    : TypedCardFeatureExpression(Value)
{
    protected override ICardFeatureType FeatureType => field ??= CardFeatureType.Registry[Id];
}
