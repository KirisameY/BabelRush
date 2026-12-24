using BabelRushR.Core.Scenery.Objects;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity;

public record EntityPlacement(IEntity Entity, double Offset) : SceneObjectPlacement(Entity, Offset);

[TomlPolymorphic(TypeDiscriminatorPropertyName = "type")]
[TomlDerivedType(typeof(DelayedRecordTypedEntityExpression), "entity")]
public interface IEntityExpression : ISceneObjectExpression
{
    IEnumerable<EntityPlacement> CreateEntities();

    IEnumerable<SceneObjectPlacement> ISceneObjectExpression.CreateObjects() => CreateEntities();
}
