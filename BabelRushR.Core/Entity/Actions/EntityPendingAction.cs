using BabelRushR.Core.Common;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

namespace BabelRushR.Core.Entity.Actions;

public sealed class EntityPendingAction : ObservableObject
{
    public EntityPendingAction(IEntityAction action, double duration)
    {
        if (!double.IsFinite(duration) || duration < 0)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Pending action duration must be finite and non-negative.");

        Action = action;
        Duration = duration;
        _remaining = duration;
    }

    public static EntityPendingAction Create(IEntityAction action, double duration) => new(action, duration);

    public static EntityPendingAction Create(IEntityActionType actionType, double duration, int value = 0) =>
        new(actionType.CreateAction(value), duration);

    public static EntityPendingAction Create(EntityActionEntry entry, double duration) =>
        new(entry.CreateAction(), duration);

    [Immutable] public IEntityAction Action { get; }
    [Immutable] public double Duration { get; }

    private double _remaining;
    public double Remaining
    {
        get => _remaining;
        private set => SetProperty(ref _remaining, Math.Clamp(value, 0, Duration));
    }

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
