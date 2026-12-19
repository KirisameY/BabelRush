using System.ComponentModel;

using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Level;

internal enum RoomLeaveReason
{
    Moved,
    RemovedFromScene,
    SceneReplaced,
}

internal sealed class EntityRoomTracker(Func<double, LevelNode?> locateRoom, Action<EntityRoomEvent, RoomLeaveReason> beforePublish)
{
    private IGamePlay? _gamePlay;
    private readonly Dictionary<IEntity, LevelNode?> _trackedEntities = [];
    private readonly Queue<(EntityRoomEvent Event, RoomLeaveReason Reason)> _eventQueue = [];
    private bool _isPublishing;

    public LevelNode? GetRoomOf(IEntity entity) => _trackedEntities.GetValueOrDefault(entity);

    public void Attach(IGamePlay gamePlay)
    {
        if (_gamePlay is not null) Detach();

        _gamePlay = gamePlay;
        gamePlay.Disposing += Detach;

        foreach (var entity in gamePlay.Scene.Objects.OfType<IEntity>().ToArray())
        {
            TrackEntity(entity);
        }
    }

    public void Detach()
    {
        if (_gamePlay is not { } gamePlay) return;

        _gamePlay = null;
        gamePlay.Disposing -= Detach;

        foreach (var entity in _trackedEntities.Keys)
        {
            entity.PropertyChanged -= OnEntityPropertyChanged;
        }
        _trackedEntities.Clear();
        _eventQueue.Clear();
    }

    public void RefreshUntrackedPositions()
    {
        if (_gamePlay is null) return;

        var candidates = _trackedEntities
            .Where(static pair => pair.Value is null)
            .Select(static pair => pair.Key)
            .ToArray();

        foreach (var entity in candidates)
        {
            if (_gamePlay is null) return;
            if (!_trackedEntities.TryGetValue(entity, out var current) || current is not null) continue;
            EvaluateEntity(entity);
        }
    }

    public void NotifySceneObjectAdded(ISceneObject obj)
    {
        if (_gamePlay is null) return;
        if (obj is IEntity entity) TrackEntity(entity);
    }

    public void NotifyBeforeSceneObjectsRemoved(IReadOnlyList<ISceneObject> objects)
    {
        if (_gamePlay is null) return;

        var enqueued = false;
        foreach (var obj in objects)
        {
            if (obj is not IEntity entity) continue;
            if (!_trackedEntities.Remove(entity, out var oldRoom)) continue;
            entity.PropertyChanged -= OnEntityPropertyChanged;
            if (oldRoom is not null)
            {
                _eventQueue.Enqueue((new EntityLeftRoomEvent(entity, oldRoom), RoomLeaveReason.RemovedFromScene));
                enqueued = true;
            }
        }

        if (enqueued) DrainEvents();
    }

    public void NotifyBeforeSceneReplaced(IScene oldScene)
    {
        if (_gamePlay is null) return;

        var oldEntities = _trackedEntities.ToArray();
        foreach (var (entity, _) in oldEntities)
        {
            entity.PropertyChanged -= OnEntityPropertyChanged;
        }
        _trackedEntities.Clear();

        foreach (var (entity, oldRoom) in oldEntities)
        {
            if (oldRoom is not null)
                _eventQueue.Enqueue((new EntityLeftRoomEvent(entity, oldRoom), RoomLeaveReason.SceneReplaced));
        }
        DrainEvents();
    }

    public void NotifyAfterSceneReplaced(IScene newScene)
    {
        if (_gamePlay is null) return;

        foreach (var entity in newScene.Objects.OfType<IEntity>().ToArray())
        {
            TrackEntity(entity);
        }
    }

    private void TrackEntity(IEntity entity)
    {
        if (_trackedEntities.ContainsKey(entity)) return;
        _trackedEntities.Add(entity, null);
        entity.PropertyChanged += OnEntityPropertyChanged;
        EvaluateEntity(entity);
    }

    private void OnEntityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ISceneObject.Position) or "" or null)) return;
        if (sender is not IEntity entity || !_trackedEntities.ContainsKey(entity)) return;
        EvaluateEntity(entity);
    }

    private void EvaluateEntity(IEntity entity)
    {
        var oldRoom = _trackedEntities[entity];
        var newRoom = locateRoom(entity.Position);
        if (ReferenceEquals(oldRoom, newRoom)) return;

        _trackedEntities[entity] = newRoom;
        if (oldRoom is not null)
            _eventQueue.Enqueue((new EntityLeftRoomEvent(entity, oldRoom), RoomLeaveReason.Moved));
        if (newRoom is not null)
            _eventQueue.Enqueue((new EntityEnteredRoomEvent(entity, newRoom), RoomLeaveReason.Moved));
        DrainEvents();
    }

    private void DrainEvents()
    {
        if (_isPublishing) return;

        _isPublishing = true;
        try
        {
            while (_eventQueue.TryDequeue(out var next))
            {
                if (_gamePlay is not { } gamePlay)
                {
                    _eventQueue.Clear();
                    break;
                }

                // 先让宿主关卡落定 CurrentRoom / PassedNodes，外部订阅者才能在事件回调中读到一致状态。
                beforePublish(next.Event, next.Reason);
                if (_gamePlay is null)
                {
                    _eventQueue.Clear();
                    break;
                }

                switch (next.Event)
                {
                    case EntityEnteredRoomEvent entered:
                        gamePlay.EventBus.Publish(entered);
                        break;
                    case EntityLeftRoomEvent left:
                        gamePlay.EventBus.Publish(left);
                        break;
                }
            }
        }
        finally
        {
            _isPublishing = false;
        }
    }
}
