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

    public IGamePlay? GamePlay { get; private set; }

    private readonly NotifiableInsertOrderedSet<ISceneObject> _objects = [];
    public IReadOnlyNotifiableSet<ISceneObject> Objects => field ??= _objects.AsReadOnlyNotifiableSet();

    public bool AddObject(ISceneObject obj)
    {
        if (Objects.Contains(obj)) return false;
        _objects.Add(obj);
        obj.AttachTo(this);

        GamePlay?.EventBus.Publish(new SceneObjectAddedToSceneEvent(obj));
        return true;
    }

    public bool RemoveObject(ISceneObject obj)
    {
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
            if (!obj.ShouldBeRemoved) continue;
            _removeBuffer.Add(obj);
        }
        if (_removeBuffer.Count == 0) return;

        // 3. 状态全部变更完毕后再分发。Publish 是同步的，
        //    若边改边发，处理函数里的增删会破坏正在进行的遍历。
        foreach (var obj in _removeBuffer)
        {
            _objects.Remove(obj);
            obj.UnattachFrom(this);
        }

        foreach (var obj in _removeBuffer)
            GamePlay?.EventBus.Publish(new SceneObjectRemovedFromSceneEvent(obj));
    }

    internal void Attach(IGamePlay gamePlay) => GamePlay = gamePlay;
    void IScene.Attach(IGamePlay gamePlay) => Attach(gamePlay);

    internal void Unattach() => GamePlay = null;
    void IScene.Unattach() => Unattach();
}