using BabelRushR.Core.Entity;

namespace BabelRushR.Core.Level;

public abstract record EntityRoomEvent(IEntity Entity, LevelNode Room) : EntityEvent(Entity);

public sealed record EntityEnteredRoomEvent(IEntity Entity, LevelNode Room) : EntityRoomEvent(Entity, Room);

public sealed record EntityLeftRoomEvent(IEntity Entity, LevelNode Room) : EntityRoomEvent(Entity, Room);
