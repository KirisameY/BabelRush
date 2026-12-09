using System.ComponentModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Scenery;

public interface IScene : INotifyPropertyChanged, IUpdatable
{
    public IGamePlay? GamePlay { get; }

    IReadOnlyNotifiableSet<ISceneObject> Objects { get; }

    /// <summary>
    /// 向 <see cref="Objects"/> 中加入给定的实体。
    /// </summary>
    /// <returns>
    /// 若加入为 <c>true</c>，反之（已存在于列表中）为 <c>false</c>。
    /// </returns>
    bool AddObject(ISceneObject obj);

    /// <summary>
    /// 从 <see cref="Objects"/> 移除该实体。
    /// </summary>
    /// <returns>
    /// 若成功找到并移除则为 <c>true</c>，反之为 <c>false</c>。
    /// </returns>
    bool RemoveObject(ISceneObject obj);

    protected internal void Attach(IGamePlay gamePlay);
    protected internal void Unattach();
}