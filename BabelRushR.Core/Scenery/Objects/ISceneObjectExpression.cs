using BabelRushR.Core.Common.Serializing;

namespace BabelRushR.Core.Scenery.Objects;

public record SceneObjectPlacement(ISceneObject Object, double Offset);

[TomlPolymorphicType(TypeDiscriminatorPropertyName = "type")]
public interface ISceneObjectExpression
{
    IEnumerable<SceneObjectPlacement> CreateObjects();
}
