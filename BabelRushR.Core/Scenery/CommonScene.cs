using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Collections;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Scenery;

public class CommonScene : ObservableObject, IScene
{
    // 复用缓冲，避免每帧产生垃圾。
    private readonly List<ISceneObject> _updateBuffer = [];
    private readonly List<ISceneObject> _removeBuffer = [];
    private readonly List<ISceneObject> _removedBuffer = [];

    public IGamePlay? GamePlay { get; private set; }

    private readonly NotifiableInsertOrderedSet<ISceneObject> _objects = [];
    public IReadOnlyNotifiableSet<ISceneObject> Objects => field ??= _objects.AsReadOnlyNotifiableSet();

    public bool AddObject(ISceneObject obj)
    {
        if (Objects.Contains(obj)) return false;
        _objects.Add(obj);
        obj.AttachTo(this);

        var gamePlay = GamePlay;
        gamePlay?.EventBus.Publish(new SceneObjectAddedToSceneEvent(obj));
        if (gamePlay is not null && obj.Scene == this)
            gamePlay.Level.NotifySceneObjectAdded(obj);
        return true;
    }

    public bool RemoveObject(ISceneObject obj)
    {
        if (!_objects.Contains(obj)) return false;
        GamePlay?.Level.NotifyBeforeSceneObjectsRemoved([obj]);
        if (!_objects.Remove(obj)) return false;
        obj.UnattachFrom(this);

        GamePlay?.EventBus.Publish(new SceneObjectRemovedFromSceneEvent(obj));
        return true;
    }


    public void Update(double delta)
    {
        // 1. 先对快照统一推进。实体在 OnUpdate 里增删 Entities 不会破坏这里的遍历。
        _updateBuffer.Clear();
        _updateBuffer.AddRange(_objects);
        foreach (var updatable in _updateBuffer.OfType<IUpdatable>()) updatable.Update(delta);

        // 2. 帧末清扫死亡实体。
        _removeBuffer.Clear();
        foreach (var obj in _updateBuffer)
        {
            if (!obj.ShouldBeRemoved || !_objects.Contains(obj)) continue;
            _removeBuffer.Add(obj);
        }
        if (_removeBuffer.Count == 0) return;

        // 3. 先通知骨架离房（此时物件仍在场景中），再统一移除并发布离场事件，
        //    避免同步事件处理器在遍历中途看到不一致的中间状态。
        var gamePlay = GamePlay;
        gamePlay?.Level.NotifyBeforeSceneObjectsRemoved(_removeBuffer);

        _removedBuffer.Clear();
        foreach (var obj in _removeBuffer)
        {
            if (!_objects.Remove(obj)) continue;
            obj.UnattachFrom(this);
            _removedBuffer.Add(obj);
        }

        foreach (var obj in _removedBuffer)
            gamePlay?.EventBus.Publish(new SceneObjectRemovedFromSceneEvent(obj));
    }

    internal void Attach(IGamePlay gamePlay) => GamePlay = gamePlay;
    void IScene.Attach(IGamePlay gamePlay) => Attach(gamePlay);

    internal void Unattach() => GamePlay = null;
    void IScene.Unattach() => Unattach();
}