using BabelRushR.Core.Common;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

namespace BabelRushR.Core.Entity.Actions;

public sealed class EntityPendingAction(IEntityAction action, double duration) : ObservableObject
{
    public static EntityPendingAction Create(IEntityAction action, double duration) => new(action, duration);

    public static EntityPendingAction Create(IEntityActionType actionType, double duration, int value = 0) =>
        new(actionType.CreateAction(value), duration);

    public static EntityPendingAction Create(IEntityActionExpression expression, double duration) =>
        new(expression.CreateAction(), duration);

    [Immutable] public IEntityAction Action => action;
    [Immutable] public double Duration { get; } = (double.IsFinite(duration) && duration >= 0) ? duration :
        throw new ArgumentOutOfRangeException(nameof(duration), duration, "Pending action duration must be finite and non-negative.");

    public double Remaining
    {
        get;
        private set => SetProperty(ref field, Math.Clamp(value, 0, Duration));
    } = duration;

    public PendingActionState State
    {
        get;
        private set => SetProperty(ref field, value);
    } = PendingActionState.Pending;

    public bool IsReady => Remaining <= 0;

    internal IEntity? Owner { get; private set; }

    internal void Attach(IEntity owner)
    {
        if (Owner is not null)
            throw new InvalidOperationException("PendingAction is already attached to an entity.");
        Owner = owner;
    }

    internal void Detach() => Owner = null;

    internal void Advance(double delta)
    {
        if (State is not PendingActionState.Pending || !double.IsFinite(delta) || delta <= 0) return;
        Remaining -= delta;
    }

    public void ModifyRemaining(double delta)
    {
        if (State is not PendingActionState.Pending || !double.IsFinite(delta)) return;
        Remaining += delta;
    }

    internal void MarkExecuting() => State = PendingActionState.Executing;
    internal void MarkExecuted() => State = PendingActionState.Executed;
    internal void MarkCancelled() => State = PendingActionState.Cancelled;
}