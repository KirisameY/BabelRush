using BabelRushR.Core.Battle;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

namespace BabelRushR.Core.Test;

public class GamePlayTests
{
    /// <summary>
    ///     手动装配一局：与 <see cref="CommonGamePlay.Create"/> 不同，这里不塞玩家实体。
    /// </summary>
    private static CommonGamePlay NewGamePlay(IScene? scene = null, IPlayerState? playerState = null)
        => TestGamePlay.Assemble(scene: scene, playerState: playerState);

    [Fact]
    public void Update_Accumulates_Time_And_Tracks_Last_Delta()
    {
        var game = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));

        game.Update(0.25);
        game.Update(0.75);

        Assert.Equal(1.0, game.Time, 6);
        Assert.Equal(0.75, game.DeltaTime, 6);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Update_Ignores_Invalid_Delta(double delta)
    {
        var game = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10), maxAP: 3, apRegeneration: 1.0);
        game.Update(0.5);

        game.Update(delta);

        Assert.Equal(0.5, game.Time, 6);
        Assert.Equal(0.5, game.DeltaTime, 6);
    }

    [Fact]
    public void Update_Drives_PlayerState_And_Scene()
    {
        var pc = new TestEntity(maxHP: 10);
        var enemy = new TestEntity(maxHP: 5);
        var game = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), pc, maxAP: 3, apRegeneration: 1.0);
        game.Scene.AddObject(enemy);

        game.Update(0.5);

        // Create 会把 PC 放进场景，因此它也应该被更新。
        Assert.Equal(1, pc.UpdateCount);
        Assert.Equal(1, enemy.UpdateCount);
        Assert.Equal(0.5, enemy.LastDelta, 6);
    }

    [Fact]
    public void AP_Is_Updated_Before_Entities_So_Effects_See_This_Frames_Cost()
    {
        CommonGamePlay? game = null;
        var apSeenByEntity = -1;
        var pc = new TestEntity(maxHP: 10)
        {
            DoUpdateCallback = _ => apSeenByEntity = game!.PlayerState.AP,
        };

        game = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), pc, maxAP: 3, apRegeneration: 4.0);
        game.Update(0.25);

        Assert.Equal(1, apSeenByEntity);
    }

    [Fact]
    public void Hand_Assembled_GamePlay_Takes_The_Scene_As_Given()
    {
        var scene = new CommonScene();
        var playerState = new CommonPlayerState(new TestEntity(maxHP: 10), maxAP: 2);

        var gamePlay = NewGamePlay(scene, playerState);

        Assert.Empty(scene.Objects);
        Assert.Same(scene, gamePlay.Scene);
        Assert.Same(playerState, gamePlay.PlayerState);
    }

    [Fact]
    public void Create_Puts_The_Player_Into_The_Scene()
    {
        var pc = new TestEntity(maxHP: 10);

        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), pc);

        Assert.Same(pc, gamePlay.PlayerState.PCEntity);
        Assert.Same(pc, Assert.Single(gamePlay.Scene.Objects));
    }

    [Fact]
    public void Create_Seeds_Randoms_With_The_Requested_Seed()
    {
        const ulong seed = 0xDEAD_BEEF_CAFE_BABEul;

        var gamePlay = CommonGamePlay.Create(seed, new TestEntity(maxHP: 10));

        Assert.Equal(seed, gamePlay.Randoms.Seed);
    }

    [Fact]
    public void Hand_Assembled_GamePlay_Exposes_The_Randoms_It_Was_Given()
    {
        var randoms = new GameRandoms(1234);

        var gamePlay = TestGamePlay.Assemble(randoms: randoms);

        Assert.Same(randoms, gamePlay.Randoms);
    }

    [Fact]
    public void Create_Defaults_To_Six_Max_AP()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));

        Assert.Equal(6, gamePlay.PlayerState.MaxAP.Value);
    }

    [Fact]
    public void EventBus_Is_One_Cached_Instance_Per_GamePlay()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));

        Assert.Same(gamePlay.EventBus, gamePlay.EventBus);
        Assert.NotSame(gamePlay.EventBus, CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10)).EventBus);
    }

    [Fact]
    public void Assembling_A_Scene_Attaches_It_To_The_GamePlay()
    {
        var scene = new CommonScene();

        var gamePlay = NewGamePlay(scene);

        Assert.Same(gamePlay, scene.GamePlay);
    }

    [Fact]
    public void Swapping_The_Scene_Moves_The_Attachment_And_Publishes_The_Replacement()
    {
        var first = new CommonScene();
        var gamePlay = NewGamePlay(first);
        var replaced = new List<GamePlaySceneReplacedEvent>();
        gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(replaced.Add);

        var second = new CommonScene();
        gamePlay.Scene = second;

        var published = Assert.Single(replaced);
        Assert.Same(first, published.OldScene);
        Assert.Same(second, published.NewScene);

        // 先摘旧的再挂新的，两边不会有同时归属一局的时刻。
        Assert.Null(first.GamePlay);
        Assert.Same(gamePlay, second.GamePlay);
        Assert.Same(second, gamePlay.Scene);
    }

    [Fact]
    public void A_Scene_That_Was_Swapped_Out_Stops_Publishing()
    {
        var first = new CommonScene();
        var gamePlay = NewGamePlay(first);
        var second = new CommonScene();
        gamePlay.Scene = second;

        var added = new List<IEntity>();
        gamePlay.EventBus.Subscribe<SceneObjectAddedToSceneEvent>(e => added.Add((IEntity)e.Object));

        first.AddObject(new TestEntity(maxHP: 5));
        Assert.Empty(added);

        second.AddObject(new TestEntity(maxHP: 5));
        Assert.Single(added);
    }

    [Fact]
    public void Setting_The_Same_Scene_Instance_Is_A_No_Op()
    {
        var scene = new CommonScene();
        var gamePlay = NewGamePlay(scene);
        var replaced = new List<GamePlaySceneReplacedEvent>();
        gamePlay.EventBus.Subscribe<GamePlaySceneReplacedEvent>(replaced.Add);
        var changed = new List<string?>();
        gamePlay.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        gamePlay.Scene = scene;

        Assert.Empty(replaced);
        Assert.Empty(changed);
        Assert.Same(gamePlay, scene.GamePlay);
    }

    [Fact]
    public void Swapping_The_Scene_Raises_PropertyChanged()
    {
        var gamePlay = NewGamePlay();
        var changed = new List<string?>();
        gamePlay.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        gamePlay.Scene = new CommonScene();

        Assert.Contains(nameof(IGamePlay.Scene), changed);
    }

    [Fact]
    public void Every_Kind_Of_Game_Event_Shares_The_GamePlayEvent_Base()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var events = new List<GamePlayEvent>();
        gamePlay.EventBus.Subscribe<GamePlayEvent>(events.Add);

        gamePlay.Scene.AddObject(new TestEntity(maxHP: 5)); // SceneObjectAddedToSceneEvent
        gamePlay.PlayerState.AP = 1;                        // APChangedEvent
        gamePlay.Scene = new CommonScene();                 // GameSceneReplacedEvent

        Assert.Collection(events,
            e => Assert.IsType<SceneObjectAddedToSceneEvent>(e),
            e => Assert.IsType<PlayerAPChangedEvent>(e),
            e => Assert.IsType<GamePlaySceneReplacedEvent>(e));

        gamePlay.Update(0.016);

        Assert.IsType<BattleUnitLeftEvent>(events[^1]);
    }

    [Fact]
    public void Defer_Drains_Fifo_And_Chains_In_Same_Frame()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var order = new List<int>();

        gamePlay.Defer(() =>
        {
            order.Add(1);
            gamePlay.Defer(() => order.Add(3));
        });
        gamePlay.Defer(() => order.Add(2));

        Assert.Empty(order);

        gamePlay.Update(0.016);

        Assert.Equal([1, 2, 3], order);
    }

    [Fact]
    public void Defer_Exceeding_Max_Steps_Throws_And_Clears_Queue()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));

        void Loop() => gamePlay.Defer(Loop);
        gamePlay.Defer(Loop);

        Assert.Throws<InvalidOperationException>(() => gamePlay.Update(0.016));

        var ran = false;
        gamePlay.Defer(() => ran = true);
        gamePlay.Update(0.016);
        Assert.True(ran);
    }

    [Fact]
    public void Dispose_Clears_And_Ignores_Deferred_Actions()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var ran = false;
        gamePlay.Defer(() => ran = true);

        gamePlay.Dispose();
        gamePlay.Defer(() => ran = true);
        gamePlay.Update(0.016);

        Assert.False(ran);
    }
}
