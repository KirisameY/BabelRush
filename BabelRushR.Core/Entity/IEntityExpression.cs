using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Entity;

public record EntityPlacement(IEntity Entity, double Offset) : SceneObjectPlacement(Entity, Offset);

[TomlPolymorphicType(TypeDiscriminatorPropertyName = "type")]
public interface IEntityExpression : ISceneObjectExpression
{
    IEnumerable<EntityPlacement> CreateEntities();

    IEnumerable<SceneObjectPlacement> ISceneObjectExpression.CreateObjects() => CreateEntities();
}
