using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.Entity.Health;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Numeric.CommonModifiers;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.EventBus.EventComponents;
using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity;

/// <summary>
/// 实体基类：负责 HP 钳制、存活判定、待执行行动推进与属性通知，行为由子类重写 <see cref="DoUpdate"/> 实现。
/// </summary>
public abstract class EntityBase(int maxHP) : SceneObjectBase, IEntity
{
    private EntityPendingAction? _pendingAction;
    private int _aliveCheckDeferralDepth;
    private bool _aliveCheckDeferred;

    public abstract RegKey DisplayKey { get; }

    public IEntityHealth Health => field ??=
        new CommonEntityHealth(maxHP)
           .WithUpdatedHandler((_, _) => RequestDetermineAlive());

    public bool IsAlive
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;
            if (!value)
            {
                // 死亡事件监听器应看到已清空的 PendingAction。
                ClearPendingAction(Scene?.GamePlay);
                Scene?.GamePlay?.EventBus.Publish(new EntityDiedEvent(this));
            }
        }
    } = maxHP > 0;

    public EntityPendingAction? PendingAction
    {
        get => _pendingAction;
        set
        {
            if (ReferenceEquals(_pendingAction, value)) return;

            if (value is not null)
            {
                if (value.State is not PendingActionState.Pending || value.Owner is not null)
                    throw new InvalidOperationException("Cannot attach a PendingAction that is already attached or finished.");
                if (!IsAlive) return;
            }

            var old = _pendingAction;
            if (old is not null)
            {
                old.Detach();
                if (old.State is PendingActionState.Pending)
                    old.MarkCancelled();
            }

            value?.Attach(this);
            _pendingAction = value;
            OnPropertyChanged();

            var gamePlay = Scene?.GamePlay;
            if (old is { State: PendingActionState.Cancelled })
                gamePlay?.EventBus.Publish(new EntityActionCancelledEvent(this, old));
            if (value is not null && ReferenceEquals(_pendingAction, value))
                gamePlay?.EventBus.Publish(new EntityActionPreparedEvent(this, value));
        }
    }

    public override bool ShouldBeRemoved => !IsAlive;
    protected virtual void DetermineAlive() => IsAlive = Health.HP > 0;

    private void RequestDetermineAlive()
    {
        if (_aliveCheckDeferralDepth > 0)
        {
            _aliveCheckDeferred = true;
            return;
        }
        DetermineAlive();
    }

    internal void BeginAliveCheckDeferral() => _aliveCheckDeferralDepth++;

    internal void EndAliveCheckDeferral()
    {
        if (_aliveCheckDeferralDepth <= 0) return;
        _aliveCheckDeferralDepth--;
        if (_aliveCheckDeferralDepth == 0 && _aliveCheckDeferred)
        {
            _aliveCheckDeferred = false;
            DetermineAlive();
        }
    }

    protected override void Unattached(IScene from)
    {
        base.Unattached(from);
        ClearPendingAction(from.GamePlay);
    }

    public void Update(double delta)
    {
        if (!IsAlive) return;
        UpdatePendingAction(delta);
        if (!IsAlive) return;
        DoUpdate(delta);
    }

    protected virtual void DoUpdate(double delta) { }

    private void ClearPendingAction(IGamePlay? gamePlay)
    {
        if (_pendingAction is not { } old) return;

        old.Detach();
        if (old.State is PendingActionState.Pending)
            old.MarkCancelled();
        _pendingAction = null;
        OnPropertyChanged(nameof(PendingAction));

        if (old.State is PendingActionState.Cancelled)
            gamePlay?.EventBus.Publish(new EntityActionCancelledEvent(this, old));
    }

    private void UpdatePendingAction(double delta)
    {
        if (_pendingAction is not { } pending) return;
        if (!double.IsFinite(delta) || delta < 0) return;

        if (pending.Remaining > 0 && delta > 0)
        {
            if (Scene?.GamePlay is { } gp)
            {
                var effectiveDelta = INumeric.CreateReadonly<double, CommonNumericModifyOrder>(delta)
                                             .WithModifier(new CommonLimitModifier(min: 0));
                var advancingEvent = gp.EventBus.Publish(
                    new EntityPendingActionAdvancingEvent(this, pending, effectiveDelta, new()));
                if (advancingEvent.Canceled || !ReferenceEquals(_pendingAction, pending) || !IsAlive) return;
                pending.Advance(effectiveDelta.Value);
            }
            else
            {
                pending.Advance(delta);
            }
        }

        if (!pending.IsReady) return;

        // 执行前先摘除槽位，避免回调重入或被误标为 Cancelled。
        pending.Detach();
        pending.MarkExecuting();
        _pendingAction = null;
        OnPropertyChanged(nameof(PendingAction));

        if (Scene?.GamePlay is not { } gamePlay)
        {
            pending.MarkCancelled();
            return;
        }

        var executingEvent = gamePlay.EventBus.Publish(new EntityActionExecutingEvent(this, pending, new()));
        if (executingEvent.Canceled || !IsAlive)
        {
            pending.MarkCancelled();
            gamePlay.EventBus.Publish(new EntityActionCancelledEvent(this, pending));
            return;
        }

        pending.Action.Act(new EntitySelfActionContext(gamePlay, this));
        pending.MarkExecuted();
        gamePlay.EventBus.Publish(new EntityActionExecutedEvent(this, pending));
    }
}