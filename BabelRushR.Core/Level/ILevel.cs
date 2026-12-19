using System.ComponentModel;

using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Level;

public interface ILevel : INotifyPropertyChanged
{
    LevelMap Map { get; }

    LevelNode CurrentFork { get; }

    LevelNode CurrentRoom { get; }

    IReadOnlyNotifiableList<LevelNode> PlacedNodes { get; }

    IReadOnlyNotifiableList<LevelNode> PassedNodes { get; }

    IReadOnlyNotifiableSet<LevelNode> SelectableNodes { get; }

    LevelNode? GetRoomAt(double position);

    bool TryGetRoomRange(LevelNode node, out RoomRange range);

    LevelNode? GetRoomOf(IEntity entity);

    bool TrySelectNext(LevelNode node);

    protected internal void Attach(IGamePlay gamePlay);

    protected internal void Unattach();

    protected internal void NotifySceneObjectAdded(ISceneObject obj);

    protected internal void NotifyBeforeSceneObjectsRemoved(IReadOnlyList<ISceneObject> objects);

    protected internal void NotifyBeforeSceneReplaced(IScene oldScene);

    protected internal void NotifyAfterSceneReplaced(IScene newScene);
}