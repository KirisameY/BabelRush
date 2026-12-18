using System.ComponentModel;

using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.EventBus;

namespace BabelRushR.Core.Level;

internal sealed class EntityRoomTracker(Func<double, LevelNode?> locateRoom, Action<EntityRoomEvent> beforePublish)
{
    private IGamePlay? _gamePlay;
    private readonly Dictionary<IEntity, LevelNode?> _trackedEntities = [];
    private readonly List<SubscriptionToken> _busSubscriptions = [];
    private readonly Queue<EntityRoomEvent> _eventQueue = [];
    private bool _isPublishing;

    public LevelNode? GetRoomOf(IEntity entity) => _trackedEntities.GetValueOrDefault(entity);

    public void Attach(IGamePlay gamePlay)
    {
        if (_gamePlay is not null) Detach();

        _gamePlay = gamePlay;
        _busSubscriptions.Add(gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(OnSceneObjectAdded));
        _busSubscriptions.Add(gamePlay.EventBus.Subscribe<SceneObjectRemovedFromSceneEvent>(OnSceneObjectRemoved));
        _busSubscriptions.Add(gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(OnSceneReplaced));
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

        foreach (var token in _busSubscriptions)
        {
            token.Dispose();
        }
        _busSubscriptions.Clear();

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

    private void TrackEntity(IEntity entity)
    {
        if (_trackedEntities.ContainsKey(entity)) return;
        _trackedEntities.Add(entity, null);
        entity.PropertyChanged += OnEntityPropertyChanged;
        EvaluateEntity(entity);
    }

    private void UntrackEntity(IEntity entity, bool publishLeave)
    {
        if (!_trackedEntities.Remove(entity, out var oldRoom)) return;
        entity.PropertyChanged -= OnEntityPropertyChanged;
        if (!publishLeave || oldRoom is null) return;

        _eventQueue.Enqueue(new EntityLeftRoomEvent(entity, oldRoom));
        DrainEvents();
    }

    private void OnSceneObjectAdded(SceneObjectAddedToSceneEvent e)
    {
        if (e.Object is IEntity entity) TrackEntity(entity);
    }

    private void OnSceneObjectRemoved(SceneObjectRemovedFromSceneEvent e)
    {
        if (e.Object is IEntity entity) UntrackEntity(entity, publishLeave: true);
    }

    private void OnSceneReplaced(GamePlaySceneReplacedEvent e)
    {
        var oldEntities = _trackedEntities.ToArray();
        foreach (var (entity, _) in oldEntities)
        {
            entity.PropertyChanged -= OnEntityPropertyChanged;
        }
        _trackedEntities.Clear();

        foreach (var (entity, oldRoom) in oldEntities)
        {
            if (oldRoom is not null) _eventQueue.Enqueue(new EntityLeftRoomEvent(entity, oldRoom));
        }
        DrainEvents();

        if (_gamePlay is null) return;

        foreach (var entity in e.NewScene.Objects.OfType<IEntity>().ToArray())
        {
            TrackEntity(entity);
        }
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
        if (oldRoom is not null) _eventQueue.Enqueue(new EntityLeftRoomEvent(entity, oldRoom));
        if (newRoom is not null) _eventQueue.Enqueue(new EntityEnteredRoomEvent(entity, newRoom));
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
                beforePublish(next);
                if (_gamePlay is null)
                {
                    _eventQueue.Clear();
                    break;
                }

                switch (next)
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
