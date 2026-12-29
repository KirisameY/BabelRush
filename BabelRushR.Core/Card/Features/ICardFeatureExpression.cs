using BabelRushR.Core.Common.Serializing;

namespace BabelRushR.Core.Card.Features;

[TomlPolymorphicType(TypeDiscriminatorPropertyName = "type")]
public interface ICardFeatureExpression
{
    ICardFeature CreateFeature();
}
