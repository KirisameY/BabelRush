using BabelRushR.Core.Common;
using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.Entity.Health;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity;

public interface IEntity : ISceneObject, IUpdatable
{
    RegKey DisplayKey { get; }

    [Immutable] IEntityHealth Health { get; }

    /// <summary>当前实体是否存活</summary>
    bool IsAlive { get; }

    EntityPendingAction? PendingAction { get; set; }

    bool ISceneObject.ShouldBeRemoved => !IsAlive;
}