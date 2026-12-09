using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.Scenery.Objects;

public abstract record SceneObjectEvent(ISceneObject Object) : GamePlayEvent;

public record SceneObjectAddedToSceneEvent(ISceneObject Object) : SceneObjectEvent(Object);
public record SceneObjectRemovedFromSceneEvent(ISceneObject Object) : SceneObjectEvent(Object);