using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class EntityRoomTests
{
    private static RegKey Key(string key) => RegKey.From("test", key);

    private static LevelNode Get(LevelMap map, string key) =>
        map.Nodes.Single(node => node.Definition.ID == Key(key));

    private static (CommonGamePlay GamePlay, CommonLevel Level, LevelMap Map) CreateLinearGame(
        TestEntity pc,
        params (string Key, double Length)[] rooms)
    {
        var builder = new LevelMapBuilder(
            new TestRoomDefinition(Key(rooms[0].Key), rooms[0].Length),
            new MapPosition(0.5, 0.9));

        var prev = builder.StartNode;
        for (var i = 1; i < rooms.Length; i++)
        {
            var next = builder.CreateNode(
                new TestRoomDefinition(Key(rooms[i].Key), rooms[i].Length),
                new MapPosition(0.5, 0.9 - i * 0.1));
            prev.ConnectTo(next);
            prev = next;
        }

        var map = builder.Build();
        var level = new CommonLevel(map);
        var gamePlay = CommonGamePlay.Create(
            (ulong)Random.Shared.NextInt64(),
            pc,
            level: new TestLevelDefinition(level));

        if (map.StartNode.NextNodes.Count == 1)
        {
            level.TrySelectNext(map.StartNode.NextNodes[0]);
        }

        return (gamePlay, level, map);
    }

    [Fact]
    public void Room_Ranges_Use_Half_Open_Intervals_And_Zero_Length_Rooms_Are_Never_Entered()
    {
        var pc = new TestEntity(maxHP: 10);
        var (_, level, map) = CreateLinearGame(pc, ("r0", 10), ("zero", 0), ("r1", 15));
        var r0 = Get(map, "r0");
        var zero = Get(map, "zero");
        var r1 = Get(map, "r1");

        Assert.True(level.TryGetRoomRange(r0, out var r0Range));
        Assert.Equal(new RoomRange(0, 10), r0Range);
        Assert.True(level.TryGetRoomRange(zero, out var zeroRange));
        Assert.Equal(new RoomRange(10, 10), zeroRange);
        Assert.True(level.TryGetRoomRange(r1, out var r1Range));
        Assert.Equal(new RoomRange(10, 25), r1Range);

        Assert.Same(r0, level.GetRoomAt(0));
        Assert.Same(r0, level.GetRoomAt(9.999));
        Assert.Same(r1, level.GetRoomAt(10));
        Assert.Same(r1, level.GetRoomAt(24.999));
        Assert.Null(level.GetRoomAt(25));
        Assert.Null(level.GetRoomAt(-0.001));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFinite_Position_Returns_Null_Room(double position)
    {
        var pc = new TestEntity(maxHP: 10);
        var (_, level, _) = CreateLinearGame(pc, ("r0", 10));

        Assert.Null(level.GetRoomAt(position));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_Room_Length_Throws_Without_Mutating_Level_State(double invalidLength)
    {
        var builder = new LevelMapBuilder(new TestRoomDefinition(Key("r0"), 10), new MapPosition(0.5, 0.9));
        var bad = builder.CreateNode(new TestRoomDefinition(Key("bad"), invalidLength), new MapPosition(0.5, 0.5));
        builder.StartNode.ConnectTo(bad);

        var map = builder.Build();
        var r0 = Get(map, "r0");
        var badNode = Get(map, "bad");
        var level = new CommonLevel(map);
        var pc = new TestEntity(maxHP: 10);
        var gamePlay = CommonGamePlay.Create(
            (ulong)Random.Shared.NextInt64(),
            pc,
            level: new TestLevelDefinition(level));

        Assert.Throws<ArgumentOutOfRangeException>(() => level.TrySelectNext(badNode));
        Assert.Same(r0, Assert.Single(level.PlacedNodes));
        Assert.Same(r0, level.CurrentFork);
        Assert.False(level.TryGetRoomRange(badNode, out _));
        Assert.Contains(badNode, level.SelectableNodes);
        Assert.Same(r0, level.GetRoomAt(5));
        Assert.Same(pc, Assert.Single(gamePlay.Scene.Objects));
    }

    [Fact]
    public void Adding_Entity_Inside_Room_Publishes_Entered_After_Object_Is_In_Scene()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var r1 = Get(map, "r1");

        var npc = new TestEntity(maxHP: 5) { Position = 12 };
        var inSceneOnEntered = false;
        LevelNode? roomOnEntered = null;
        var events = new List<GamePlayEvent>();
        gamePlay.EventBus.Subscribe<GamePlayEvent>(events.Add);
        gamePlay.EventBus.Subscribe<EntityEnteredRoomEvent>(e =>
        {
            if (e.Entity != npc) return;
            inSceneOnEntered = gamePlay.Scene.Objects.Contains(npc);
            roomOnEntered = level.GetRoomOf(npc);
        });

        gamePlay.Scene.AddObject(npc);

        Assert.True(inSceneOnEntered);
        Assert.Same(r1, roomOnEntered);
        var addedIndex = events.FindIndex(e => e is SceneObjectAddedToSceneEvent added && added.Object == npc);
        var enteredIndex = events.FindIndex(e => e is EntityEnteredRoomEvent entered && entered.Entity == npc && entered.Room == r1);
        Assert.True(addedIndex >= 0);
        Assert.True(enteredIndex > addedIndex);
        Assert.Same(r1, level.GetRoomOf(npc));
    }

    [Fact]
    public void Adding_Entity_Inside_Room_Does_Not_Nest_Entered_Inside_Added_Handler()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, _, _) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var npc = new TestEntity(maxHP: 5) { Position = 12 };

        var trace = new List<string>();
        gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(e =>
        {
            if (e.Object != npc) return;
            trace.Add("added:begin");
            trace.Add("added:end");
        });
        gamePlay.EventBus.Subscribe<EntityEnteredRoomEvent>(e =>
        {
            if (e.Entity != npc) return;
            trace.Add("entered");
        });

        gamePlay.Scene.AddObject(npc);

        Assert.Equal(["added:begin", "added:end", "entered"], trace);
    }

    [Fact]
    public void Moving_Between_Rooms_Publishes_Left_Then_Entered_Forward_And_Backward()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var r0 = Get(map, "r0");
        var r1 = Get(map, "r1");

        var npc = new TestEntity(maxHP: 5) { Position = 5 };
        gamePlay.Scene.AddObject(npc);

        var roomEvents = new List<EntityRoomEvent>();
        var entityEvents = new List<EntityEvent>();
        var sceneEvents = new List<SceneObjectEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(roomEvents.Add);
        gamePlay.EventBus.Subscribe<EntityEvent>(entityEvents.Add);
        gamePlay.EventBus.Subscribe<SceneObjectEvent>(sceneEvents.Add);

        npc.Position = 12;

        Assert.Collection(roomEvents,
            e =>
            {
                var left = Assert.IsType<EntityLeftRoomEvent>(e);
                Assert.Same(npc, left.Entity);
                Assert.Same(r0, left.Room);
            },
            e =>
            {
                var entered = Assert.IsType<EntityEnteredRoomEvent>(e);
                Assert.Same(npc, entered.Entity);
                Assert.Same(r1, entered.Room);
            });
        Assert.Equal(roomEvents.Cast<EntityEvent>(), entityEvents);
        Assert.Equal(roomEvents.Cast<SceneObjectEvent>(), sceneEvents);
        Assert.Same(r1, level.GetRoomOf(npc));

        roomEvents.Clear();
        npc.Position = 3;

        Assert.Collection(roomEvents,
            e =>
            {
                var left = Assert.IsType<EntityLeftRoomEvent>(e);
                Assert.Same(npc, left.Entity);
                Assert.Same(r1, left.Room);
            },
            e =>
            {
                var entered = Assert.IsType<EntityEnteredRoomEvent>(e);
                Assert.Same(npc, entered.Entity);
                Assert.Same(r0, entered.Room);
            });
        Assert.Same(r0, level.GetRoomOf(npc));
    }

    [Fact]
    public void Moving_Within_Same_Room_Publishes_No_Room_Events()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10));
        var r0 = Get(map, "r0");

        var events = new List<EntityRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(events.Add);

        pc.Position = 2;
        pc.Position = 9.9;

        Assert.Empty(events);
        Assert.Same(r0, level.GetRoomOf(pc));
    }

    [Fact]
    public void Removing_Or_Sweeping_Dead_Entity_Publishes_Left_Before_Removal_And_Stops_Tracking()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var r0 = Get(map, "r0");
        var r1 = Get(map, "r1");

        var removable = new TestEntity(maxHP: 5) { Position = 4 };
        var mortal = new TestEntity(maxHP: 5) { Position = 14 };
        gamePlay.Scene.AddObject(removable);
        gamePlay.Scene.AddObject(mortal);

        var events = new List<GamePlayEvent>();
        var leftStates = new List<(IEntity Entity, LevelNode Room, bool InScene, LevelNode? TrackedRoom)>();
        gamePlay.EventBus.Subscribe<GamePlayEvent>(events.Add);
        gamePlay.EventBus.Subscribe<EntityLeftRoomEvent>(e =>
            leftStates.Add((e.Entity, e.Room, gamePlay.Scene.Objects.Contains(e.Entity), level.GetRoomOf(e.Entity))));

        gamePlay.Scene.RemoveObject(removable);
        var removableLeftIndex = events.FindIndex(e => e is EntityLeftRoomEvent left && left.Entity == removable);
        var removableRemovedIndex = events.FindIndex(e => e is SceneObjectRemovedFromSceneEvent removed && removed.Object == removable);
        Assert.True(removableLeftIndex >= 0);
        Assert.True(removableRemovedIndex > removableLeftIndex);
        Assert.Equal((removable, r0, true, (LevelNode?)null), Assert.Single(leftStates));
        Assert.Null(level.GetRoomOf(removable));

        events.Clear();
        leftStates.Clear();
        removable.Position = 15;
        Assert.Empty(events);

        mortal.Health.HP = 0;
        events.Clear();
        gamePlay.Update(0.016);

        var mortalLeftIndex = events.FindIndex(e => e is EntityLeftRoomEvent left && left.Entity == mortal);
        var mortalRemovedIndex = events.FindIndex(e => e is SceneObjectRemovedFromSceneEvent removed && removed.Object == mortal);
        Assert.True(mortalLeftIndex >= 0);
        Assert.True(mortalRemovedIndex > mortalLeftIndex);
        Assert.Equal((mortal, r1, true, (LevelNode?)null), Assert.Single(leftStates));
        Assert.Null(level.GetRoomOf(mortal));

        events.Clear();
        mortal.Position = 2;
        Assert.Empty(events);
    }

    [Fact]
    public void Removing_PC_From_Scene_Does_Not_Advance_PassedNodes_Even_If_Past_Room_End()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 5 };
        var (gamePlay, level, _) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        Assert.Empty(level.PassedNodes);

        gamePlay.Scene.RemoveObject(pc);

        Assert.Empty(level.PassedNodes);
    }

    [Fact]
    public void Non_Entity_SceneObject_Does_Not_Emit_Room_Events()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, _, _) = CreateLinearGame(pc, ("r0", 10));

        var events = new List<EntityRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(events.Add);

        var prop = new TestSceneObject { Position = 2 };
        gamePlay.Scene.AddObject(prop);
        prop.Position = 15;
        gamePlay.Scene.RemoveObject(prop);

        Assert.Empty(events);
    }

    [Fact]
    public void Replacing_Scene_Leaves_Old_Entities_And_Tracks_New_Scene_Entities()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 2 };
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var r0 = Get(map, "r0");
        var r1 = Get(map, "r1");

        var oldNpc = new TestEntity(maxHP: 5) { Position = 4 };
        gamePlay.Scene.AddObject(oldNpc);

        var newScene = new CommonScene();
        var newNpc = new TestEntity(maxHP: 5) { Position = 15 };
        newScene.AddObject(newNpc);

        var roomEvents = new List<EntityRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(roomEvents.Add);

        var trace = new List<string>();
        gamePlay.EventBus.Subscribe<EntityLeftRoomEvent>(e => trace.Add($"left:{(e.Entity == pc ? "pc" : "old")}"));
        gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(_ =>
        {
            trace.Add("replaced:begin");
            trace.Add("replaced:end");
        });
        gamePlay.EventBus.Subscribe<EntityEnteredRoomEvent>(e => trace.Add($"entered:{(e.Entity == newNpc ? "new" : "other")}"));

        gamePlay.Scene = newScene;

        Assert.Equal(["left:pc", "left:old", "replaced:begin", "replaced:end", "entered:new"], trace);
        Assert.Collection(roomEvents,
            e =>
            {
                var left = Assert.IsType<EntityLeftRoomEvent>(e);
                Assert.Same(pc, left.Entity);
                Assert.Same(r0, left.Room);
            },
            e =>
            {
                var left = Assert.IsType<EntityLeftRoomEvent>(e);
                Assert.Same(oldNpc, left.Entity);
                Assert.Same(r0, left.Room);
            },
            e =>
            {
                var entered = Assert.IsType<EntityEnteredRoomEvent>(e);
                Assert.Same(newNpc, entered.Entity);
                Assert.Same(r1, entered.Room);
            });

        Assert.Null(level.GetRoomOf(oldNpc));
        Assert.Same(r1, level.GetRoomOf(newNpc));

        roomEvents.Clear();
        oldNpc.Position = 12;
        Assert.Empty(roomEvents);
    }

    [Fact]
    public void Detached_Or_Disposed_Level_Stops_Tracking_And_Publishing()
    {
        var pc = new TestEntity(maxHP: 10) { Position = 2 };
        var (gamePlay, oldLevel, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10));
        var r0 = Get(map, "r0");
        Assert.Same(r0, oldLevel.GetRoomOf(pc));

        var replacementBuilder = new LevelMapBuilder(new TestRoomDefinition(Key("next_r0"), 10), new MapPosition(0.5, 0.5));
        var replacementMap = replacementBuilder.Build();
        var replacementLevel = new CommonLevel(replacementMap);
        var nextR0 = Get(replacementMap, "next_r0");

        var events = new List<EntityRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(events.Add);

        gamePlay.SetLevel(new TestLevelDefinition(replacementLevel));

        var entered = Assert.Single(events);
        Assert.IsType<EntityEnteredRoomEvent>(entered);
        Assert.Same(nextR0, entered.Room);
        Assert.Null(oldLevel.GetRoomOf(pc));
        Assert.Same(nextR0, replacementLevel.GetRoomOf(pc));

        events.Clear();
        gamePlay.Dispose();
        pc.Position = 20;

        Assert.Empty(events);
        Assert.Null(replacementLevel.GetRoomOf(pc));
    }

    [Fact]
    public void Reentrant_Teleport_Or_Removal_Inside_Room_Event_Maintains_Causal_Order()
    {
        var pc = new TestEntity(maxHP: 10);
        var (gamePlay, level, map) = CreateLinearGame(pc, ("r0", 10), ("r1", 10), ("r2", 10));
        var r0 = Get(map, "r0");
        var r1 = Get(map, "r1");
        var r2 = Get(map, "r2");

        var mover = new TestEntity(maxHP: 5) { Position = 5 };
        gamePlay.Scene.AddObject(mover);

        var teleportedOnce = false;
        var events = new List<EntityRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityRoomEvent>(e =>
        {
            events.Add(e);
            if (!teleportedOnce && e is EntityLeftRoomEvent left && left.Entity == mover && left.Room == r0)
            {
                teleportedOnce = true;
                mover.Position = 25;
            }
        });

        mover.Position = 15;

        Assert.Collection(events,
            e => Assert.Equal(new EntityLeftRoomEvent(mover, r0), e),
            e => Assert.Equal(new EntityEnteredRoomEvent(mover, r1), e),
            e => Assert.Equal(new EntityLeftRoomEvent(mover, r1), e),
            e => Assert.Equal(new EntityEnteredRoomEvent(mover, r2), e));
        Assert.Same(r2, level.GetRoomOf(mover));

        events.Clear();
        var removedOnce = false;
        using var sub = gamePlay.EventBus.Subscribe<EntityLeftRoomEvent>(e =>
        {
            if (!removedOnce && e.Entity == mover && e.Room == r2)
            {
                removedOnce = true;
                gamePlay.Scene.RemoveObject(mover);
            }
        });

        mover.Position = 5;

        Assert.Collection(events,
            e => Assert.Equal(new EntityLeftRoomEvent(mover, r2), e),
            e => Assert.Equal(new EntityEnteredRoomEvent(mover, r0), e),
            e => Assert.Equal(new EntityLeftRoomEvent(mover, r0), e));
        Assert.Null(level.GetRoomOf(mover));
    }

    [Fact]
    public void Selecting_Next_Room_Enters_Entity_Already_Waiting_Past_Boundary()
    {
        var builder = new LevelMapBuilder(new TestRoomDefinition(Key("r0"), 10), new MapPosition(0.5, 0.9));
        var r1Builder = builder.CreateNode(new TestRoomDefinition(Key("r1"), 10), new MapPosition(0.5, 0.5));
        builder.StartNode.ConnectTo(r1Builder);
        var map = builder.Build();
        var r0 = Get(map, "r0");
        var r1 = Get(map, "r1");

        var pc = new TestEntity(maxHP: 10) { Position = 10 };
        var level = new CommonLevel(map);
        var gamePlay = CommonGamePlay.Create(
            (ulong)Random.Shared.NextInt64(),
            pc,
            level: new TestLevelDefinition(level));

        Assert.Null(level.GetRoomOf(pc));
        Assert.Same(r0, level.CurrentRoom);

        var entered = new List<EntityEnteredRoomEvent>();
        gamePlay.EventBus.Subscribe<EntityEnteredRoomEvent>(entered.Add);

        Assert.True(level.TrySelectNext(r1));

        var evt = Assert.Single(entered);
        Assert.Same(pc, evt.Entity);
        Assert.Same(r1, evt.Room);
        Assert.Same(r1, level.GetRoomOf(pc));
        Assert.Same(r1, level.CurrentRoom);
    }

    private sealed class TestSceneObject : SceneObjectBase { }
}
