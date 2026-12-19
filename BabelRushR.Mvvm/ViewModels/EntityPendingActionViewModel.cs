using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.Entity.Actions;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class EntityPendingActionViewModel(EntityPendingAction pending)
    : ViewModelBase<EntityPendingActionViewModel>(pending, Reactions)
{
    private static readonly PropertyChangeReactor<EntityPendingActionViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<EntityPendingActionViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(EntityPendingAction.Remaining)] = ([], [nameof(Remaining), nameof(Progress), nameof(RemainingRatio)]),
            [nameof(EntityPendingAction.State)]     = ([], [nameof(State)]),
        }.ToFrozenDictionary()
    );

    internal EntityPendingAction Source => pending;

    public EntityActionViewModel Action => field ??= Track(new EntityActionViewModel(pending.Action));
    public double Duration => pending.Duration;
    public double Remaining => pending.Remaining;
    public double Progress => Duration > 0 ? Math.Clamp((Duration - Remaining) / Duration, 0.0, 1.0) : 1.0;
    public double RemainingRatio => Duration > 0 ? Math.Clamp(Remaining / Duration, 0.0, 1.0) : 0.0;
    public PendingActionState State => pending.State;
}
