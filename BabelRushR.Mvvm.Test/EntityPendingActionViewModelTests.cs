using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;
using BabelRushR.Core.Numeric.CommonModifiers;
using BabelRushR.Mvvm.ViewModels;

namespace BabelRushR.Mvvm.Test;

public class EntityPendingActionViewModelTests
{
    [Fact]
    public void EntityViewModel_Starts_Without_PendingAction_And_Reacts_When_Set()
    {
        var entity = new TestEntity(maxHP: 10);
        var vm = new EntityViewModel(entity);
        var notified = NotificationRecorder.PropertyNames(vm);

        Assert.Null(vm.PendingAction);
        Assert.False(vm.HasPendingAction);

        entity.PendingAction = EntityPendingAction.Create(ConstantEntityActionTypes.Attack, 4.0, 6);

        Assert.NotNull(vm.PendingAction);
        Assert.True(vm.HasPendingAction);
        Assert.Equal(ConstantEntityActionTypes.Attack.ID, vm.PendingAction!.Action.TypeID);
        Assert.Equal(6, vm.PendingAction.Action.Value.Value);
        Assert.Contains(nameof(EntityViewModel.PendingAction), notified);
        Assert.Contains(nameof(EntityViewModel.HasPendingAction), notified);
    }

    [Fact]
    public void PendingActionViewModel_Tracks_Remaining_Progress_And_State()
    {
        var entity = new TestEntity(maxHP: 10);
        var pending = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 4.0);
        entity.PendingAction = pending;

        var vm = new EntityPendingActionViewModel(pending);
        var notified = NotificationRecorder.PropertyNames(vm);

        Assert.Equal(4.0, vm.Duration, 10);
        Assert.Equal(4.0, vm.Remaining, 10);
        Assert.Equal(0.0, vm.Progress, 10);
        Assert.Equal(1.0, vm.RemainingRatio, 10);
        Assert.Equal(PendingActionState.Pending, vm.State);
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, vm.Action.TypeID);

        entity.Update(1.0);

        Assert.Equal(3.0, vm.Remaining, 10);
        Assert.Equal(0.25, vm.Progress, 10);
        Assert.Equal(0.75, vm.RemainingRatio, 10);
        Assert.Contains(nameof(EntityPendingActionViewModel.Remaining), notified);
        Assert.Contains(nameof(EntityPendingActionViewModel.Progress), notified);
        Assert.Contains(nameof(EntityPendingActionViewModel.RemainingRatio), notified);

        entity.PendingAction = null;

        Assert.Equal(PendingActionState.Cancelled, vm.State);
        Assert.Contains(nameof(EntityPendingActionViewModel.State), notified);
    }

    [Fact]
    public void Replacing_Clearing_And_Disposing_EntityViewModel_Stops_Child_ViewModel_Subscriptions()
    {
        var entity = new TestEntity(maxHP: 10);
        var vm = new EntityViewModel(entity);

        var firstPending = EntityPendingAction.Create(ConstantEntityActionTypes.Attack, 2.0, 3);
        entity.PendingAction = firstPending;
        var firstVm = vm.PendingAction!;
        var firstActionVm = firstVm.Action;
        var firstNotified = NotificationRecorder.PropertyNames(firstVm);
        var firstActionNotified = NotificationRecorder.PropertyNames(firstActionVm);

        var secondPending = EntityPendingAction.Create(ConstantEntityActionTypes.Attack, 5.0, 8);
        entity.PendingAction = secondPending;
        var secondVm = vm.PendingAction!;
        var secondActionVm = secondVm.Action;
        var secondNotified = NotificationRecorder.PropertyNames(secondVm);
        var secondActionNotified = NotificationRecorder.PropertyNames(secondActionVm);

        // 替换后旧 VM 不再接收源对象通知，新 VM 正常工作。
        firstNotified.Clear();
        firstActionNotified.Clear();
        firstPending.ModifyRemaining(-0.5);
        ((IValuedEntityAction)firstPending.Action).Value.AddModifier(new CommonBaseAdditionModifier(1));
        Assert.Empty(firstNotified);
        Assert.Empty(firstActionNotified);

        Assert.NotSame(firstVm, secondVm);
        Assert.Equal(8, secondActionVm.Value.Value);
        secondPending.ModifyRemaining(-1.0);
        Assert.Contains(nameof(EntityPendingActionViewModel.Remaining), secondNotified);

        entity.PendingAction = null;
        Assert.Null(vm.PendingAction);
        Assert.False(vm.HasPendingAction);
        secondNotified.Clear();
        secondActionNotified.Clear();
        secondPending.ModifyRemaining(-0.5);
        ((IValuedEntityAction)secondPending.Action).Value.AddModifier(new CommonBaseAdditionModifier(1));
        Assert.Empty(secondNotified);
        Assert.Empty(secondActionNotified);

        var thirdPending = EntityPendingAction.Create(ConstantEntityActionTypes.Attack, 1.0, 4);
        entity.PendingAction = thirdPending;
        var thirdVm = vm.PendingAction!;
        var thirdActionVm = thirdVm.Action;
        var thirdNotified = NotificationRecorder.PropertyNames(thirdVm);
        var thirdActionNotified = NotificationRecorder.PropertyNames(thirdActionVm);

        vm.Dispose();

        thirdPending.ModifyRemaining(-0.5);
        ((IValuedEntityAction)thirdPending.Action).Value.AddModifier(new CommonBaseAdditionModifier(1));
        Assert.Empty(thirdNotified);
        Assert.Empty(thirdActionNotified);
    }
}
