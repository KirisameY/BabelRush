using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Entity;

/// <summary>
/// 实体相关事件的基类型。
/// </summary>
public abstract record EntityEvent(IEntity Entity) : SceneObjectEvent(Entity);

/// <summary>
/// 实体被判定爲死亡時發出。
/// </summary>
public record EntityDiedEvent(IEntity Entity) : EntityEvent(Entity);