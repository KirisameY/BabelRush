using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Scenery.Objects;

public record SceneObjectPlacement(ISceneObject Object, double Offset);

[TomlPolymorphic(TypeDiscriminatorPropertyName = "type")]
[TomlDerivedType(typeof(DelayedRecordTypedEntityExpression), "entity.id")]
[TomlDerivedType(typeof(EnemyGroupExpression), "enemy_group")]
public interface ISceneObjectExpression
{
    IEnumerable<SceneObjectPlacement> CreateObjects();
}
