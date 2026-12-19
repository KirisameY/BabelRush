using BabelRushR.Core.Numeric;

using KirisameY.EventBus.EventComponents;
using KirisameY.Numeric;

namespace BabelRushR.Core.Entity.Actions;

public abstract record EntityPendingActionEvent(IEntity Entity, EntityPendingAction PendingAction) : EntityEvent(Entity);

public sealed record EntityPendingActionAdvancingEvent(
    IEntity Entity,
    EntityPendingAction PendingAction,
    IModifierEditableNumeric<double, CommonNumericModifyOrder> Delta,
    EventCancelToken CancelToken
) : EntityPendingActionEvent(Entity, PendingAction), ICancelableEvent;

public sealed record EntityActionExecutingEvent(
    IEntity Entity,
    EntityPendingAction PendingAction,
    EventCancelToken CancelToken
) : EntityPendingActionEvent(Entity, PendingAction), ICancelableEvent;

public sealed record EntityActionPreparedEvent(
    IEntity Entity,
    EntityPendingAction PendingAction
) : EntityPendingActionEvent(Entity, PendingAction);

public sealed record EntityActionExecutedEvent(
    IEntity Entity,
    EntityPendingAction PendingAction
) : EntityPendingActionEvent(Entity, PendingAction);

public sealed record EntityActionCancelledEvent(
    IEntity Entity,
    EntityPendingAction PendingAction
) : EntityPendingActionEvent(Entity, PendingAction);
