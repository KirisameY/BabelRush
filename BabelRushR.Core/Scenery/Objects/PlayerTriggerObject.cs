using System.Runtime.CompilerServices;

using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.Scenery.Objects;

public abstract class PlayerTriggerObject(double range) : SceneObjectBase, IUpdatable
{
    private IEntity? _pc;

    private static readonly ConditionalWeakTable<IScene, List<PlayerTriggerObject>> _unattached = [];

    public double Range { get; } = double.IsFinite(range) && range >= 0
        ? range
        : throw new ArgumentOutOfRangeException(nameof(range), range, "Trigger range must be a finite non-negative number.");

    protected sealed override void Attached(IScene to)
    {
        if (to.GamePlay is not { } gamePlay)
        {
            var pending = _unattached.GetOrCreateValue(to);
            if (!pending.Contains(this)) pending.Add(this);
            return;
        }

        if (gamePlay.PlayerState.PCEntity is { } pc)
        {
            _pc = pc;
        }
    }

    protected sealed override void Unattached(IScene from)
    {
        _pc = null;
        if (_unattached.TryGetValue(from, out var pending))
        {
            pending.Remove(this);
        }
    }

    public void Update(double delta)
    {
        if (ShouldBeRemoved || _pc is null || Scene?.GamePlay is null || _pc.Scene != Scene) return;
        var pos = _pc.Position;
        if (Math.Abs(pos - Position) <= Range) Triggered(_pc);
    }

    protected abstract void Triggered(IEntity pc);

    private static void AttachPending(IGamePlay gamePlay, IScene scene)
    {
        if (!_unattached.Remove(scene, out var triggers)) return;
        var pcEntity = gamePlay.PlayerState.PCEntity;
        foreach (var trigger in triggers)
        {
            if (trigger.Scene == scene) trigger._pc = pcEntity;
        }
    }


    [GamePlayAttachedLogic]
    private class EventBusPreAttacher : IGamePlayAttachedLogic
    {
        public static IDisposable? Register(IGamePlay gamePlay)
        {
            AttachPending(gamePlay, gamePlay.Scene);
            gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(e => AttachPending(gamePlay, e.NewScene));
            return null;
        }
    }
}