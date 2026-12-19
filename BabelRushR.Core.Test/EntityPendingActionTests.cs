using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class EntityPendingActionTests
{
    [Fact]
    public void ValuedDelegateEntityAction_Value_Is_Stable_Across_Reads_And_Retains_Modifiers()
    {
        var action = (IValuedEntityAction)ConstantEntityActionTypes.Attack.CreateAction(6);

        Assert.Equal(RegKey.From("core", "attack"), action.TypeID);
        action.Value.AddModifier(new CommonBaseAdditionModifier(3));

        Assert.Equal(9, action.Value.Value);
        Assert.Same(action.Value, action.Value);
    }

    [Fact]
    public void ActionTypes_Propagate_TypeID_And_Idle_Is_NoOp()
    {
        var idle = ConstantEntityActionTypes.Idle.CreateAction(0);
        var placeholder = PlaceHolderEntityActionType.Instance.CreateAction(0);
        var delegateType = new DelegateEntityActionType(RegKey.From("test", "noop"), (_, _) => { });
        var delegateAction = delegateType.CreateAction(0);

        Assert.Equal(RegKey.From("core", "idle"), idle.TypeID);
        Assert.Equal(PlaceHolderEntityActionType.Instance.ID, placeholder.TypeID);
        Assert.Equal(RegKey.From("test", "noop"), delegateAction.TypeID);

        var gamePlay = TestGamePlay.Assemble();
        var entity = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entity);
        idle.Act(new EntitySelfActionContext(gamePlay, entity));
        Assert.Equal(10, entity.Health.HP);
    }

    [Fact]
    public void PendingAction_Rejects_Invalid_Duration()
    {
        var action = ConstantEntityActionTypes.Idle.CreateAction(0);

        Assert.Throws<ArgumentOutOfRangeException>(() => EntityPendingAction.Create(action, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntityPendingAction.Create(action, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntityPendingAction.Create(action, double.PositiveInfinity));
    }

    [Fact]
    public void Setting_Replacing_And_Clearing_PendingAction_Publishes_Ordered_Events_And_Single_Notification()
    {
        var gamePlay = TestGamePlay.Assemble();
        var entity = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entity);

        var events = new List<string>();
        var notifications = new List<string?>();
        entity.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        gamePlay.EventBus.Subscribe<EntityActionPreparedEvent>(e => events.Add($"prepared:{ReferenceEquals(e.PendingAction, entity.PendingAction)}"));
        gamePlay.EventBus.Subscribe<EntityActionCancelledEvent>(e => events.Add($"cancelled:{e.PendingAction.State}"));

        var first = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 2.0);
        var second = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 3.0);

        entity.PendingAction = first;
        entity.PendingAction = second;
        entity.PendingAction = null;

        Assert.Equal(PendingActionState.Cancelled, first.State);
        Assert.Equal(PendingActionState.Cancelled, second.State);
        Assert.Null(entity.PendingAction);
        Assert.Equal(
            ["prepared:True", "cancelled:Cancelled", "prepared:True", "cancelled:Cancelled"],
            events);
        Assert.Equal([nameof(IEntity.PendingAction), nameof(IEntity.PendingAction), nameof(IEntity.PendingAction)], notifications);
    }

    [Fact]
    public void Setting_Already_Attached_Or_Finished_PendingAction_Throws_And_Dead_Entity_Ignores_New_Action()
    {
        var entityA = new TestEntity(maxHP: 10);
        var entityB = new TestEntity(maxHP: 10);
        var pending = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 1.0);

        entityA.PendingAction = pending;
        Assert.Throws<InvalidOperationException>(() => entityB.PendingAction = pending);

        entityA.PendingAction = null;
        Assert.Equal(PendingActionState.Cancelled, pending.State);
        Assert.Throws<InvalidOperationException>(() => entityB.PendingAction = pending);

        var dead = new TestEntity(maxHP: 10);
        dead.Health.HP = 0;
        var fresh = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 1.0);
        dead.PendingAction = fresh;

        Assert.Null(dead.PendingAction);
        Assert.Equal(PendingActionState.Pending, fresh.State);
    }

    [Fact]
    public void Update_Advances_And_Executes_PendingAction_Before_DoUpdate_And_ShortCircuits_On_SelfKill()
    {
        var gamePlay = TestGamePlay.Assemble();
        var order = new List<string>();
        var entity = new CallbackTestEntity(maxHP: 10, onUpdate: _ => order.Add("do_update"));
        gamePlay.Scene.AddObject(entity);

        var selfKillAction = new DelegateEntityAction(
            RegKey.From("test", "self_kill"),
            (_, ctx) =>
            {
                order.Add("action");
                ctx.Actor.Health.HP = 0;
            });

        var pending = EntityPendingAction.Create(selfKillAction, 1.0);
        entity.PendingAction = pending;

        entity.Update(0.4);
        Assert.Equal(0.6, pending.Remaining, 6);
        Assert.Equal(["do_update"], order);

        order.Clear();
        entity.Update(0.6);

        Assert.Equal(PendingActionState.Executed, pending.State);
        Assert.False(entity.IsAlive);
        Assert.Null(entity.PendingAction);
        Assert.Equal(["action"], order);
    }

    [Fact]
    public void Advancing_Hook_Supports_Freeze_Slow_And_Accelerate()
    {
        var gamePlay = TestGamePlay.Assemble();
        var entity = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entity);

        var freeze = false;
        var scale = 1.0;
        gamePlay.EventBus.Subscribe<EntityPendingActionAdvancingEvent>(e =>
        {
            if (freeze)
            {
                e.CancelToken.Cancel();
                return;
            }
            e.Delta.AddModifier(Modifier.Of(CommonNumericModifyOrder.Multiple, (ref double v) => v *= scale));
        });

        var pending = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 10.0);
        entity.PendingAction = pending;

        freeze = true;
        entity.Update(2.0);
        Assert.Equal(10.0, pending.Remaining, 6);

        freeze = false;
        scale = 0.5;
        entity.Update(2.0);
        Assert.Equal(9.0, pending.Remaining, 6);

        scale = 2.0;
        entity.Update(1.5);
        Assert.Equal(6.0, pending.Remaining, 6);
    }

    [Fact]
    public void Executing_Hook_Can_Cancel_Execution_And_Publishes_Cancelled_Event()
    {
        var gamePlay = TestGamePlay.Assemble();
        var entity = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entity);

        var actCalled = false;
        var events = new List<string>();
        gamePlay.EventBus.Subscribe<EntityActionExecutingEvent>(e =>
        {
            events.Add("executing");
            e.CancelToken.Cancel();
        });
        gamePlay.EventBus.Subscribe<EntityActionExecutedEvent>(_ => events.Add("executed"));
        gamePlay.EventBus.Subscribe<EntityActionCancelledEvent>(e => events.Add($"cancelled:{e.PendingAction.State}"));

        var pending = EntityPendingAction.Create(
            new DelegateEntityAction(RegKey.From("test", "hit"), (_, _) => actCalled = true),
            1.0);
        entity.PendingAction = pending;

        entity.Update(1.0);

        Assert.False(actCalled);
        Assert.Null(entity.PendingAction);
        Assert.Equal(PendingActionState.Cancelled, pending.State);
        Assert.Equal(["executing", "cancelled:Cancelled"], events);
    }

    [Fact]
    public void Ready_Attack_PendingAction_Damages_Nearest_Opponent_In_Battle()
    {
        var gamePlay = TestGamePlay.Assemble();
        var player = new TestEntity(maxHP: 20) { Position = 0 };
        var enemy = new TestEntity(maxHP: 12) { Position = 5 };
        gamePlay.Scene.AddObject(player);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(player, BattleSide.Ally);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);

        var executed = false;
        gamePlay.EventBus.Subscribe<EntityActionExecutedEvent>(e =>
        {
            if (ReferenceEquals(e.Entity, enemy)) executed = true;
        });

        enemy.PendingAction = EntityPendingAction.Create(ConstantEntityActionTypes.Attack, 1.5, 7);
        enemy.Update(1.0);
        Assert.Equal(20, player.Health.HP);

        enemy.Update(0.5);
        Assert.True(executed);
        Assert.Equal(13, player.Health.HP);
        Assert.Null(enemy.PendingAction);
    }

    [Fact]
    public void Death_And_Removal_From_Scene_Cancel_And_Clear_PendingAction()
    {
        var gamePlay = TestGamePlay.Assemble();
        var deathEvents = new List<string>();
        var entityOnDeath = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entityOnDeath);
        gamePlay.EventBus.Subscribe<EntityActionCancelledEvent>(e =>
        {
            if (ReferenceEquals(e.Entity, entityOnDeath)) deathEvents.Add("cancelled");
        });
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e =>
        {
            if (ReferenceEquals(e.Entity, entityOnDeath)) deathEvents.Add($"died:pending_null={entityOnDeath.PendingAction is null}");
        });

        var pendingOnDeath = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 3.0);
        entityOnDeath.PendingAction = pendingOnDeath;
        entityOnDeath.Health.HP = 0;

        Assert.Equal(PendingActionState.Cancelled, pendingOnDeath.State);
        Assert.Equal(["cancelled", "died:pending_null=True"], deathEvents);

        var entityOnRemove = new TestEntity(maxHP: 10);
        gamePlay.Scene.AddObject(entityOnRemove);
        var removeCancelled = false;
        gamePlay.EventBus.Subscribe<EntityActionCancelledEvent>(e =>
        {
            if (ReferenceEquals(e.Entity, entityOnRemove)) removeCancelled = true;
        });

        var pendingOnRemove = EntityPendingAction.Create(ConstantEntityActionTypes.Idle, 3.0);
        entityOnRemove.PendingAction = pendingOnRemove;
        gamePlay.Scene.RemoveObject(entityOnRemove);

        Assert.True(removeCancelled);
        Assert.Null(entityOnRemove.PendingAction);
        Assert.Equal(PendingActionState.Cancelled, pendingOnRemove.State);
    }

    private sealed class CallbackTestEntity(int maxHP, Action<double> onUpdate) : EntityBase(maxHP)
    {
        public override RegKey DisplayKey => field ??= RegKey.From("test", "callback");

        protected override void DoUpdate(double delta) => onUpdate(delta);
    }
}
