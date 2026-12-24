using System.Reflection;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.GamePlay.Overlays;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

[Collection("Registry")]
public class GamePlayViewModelTests
{
    [Fact]
    public void Update_Advances_The_GamePlay()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);

        viewModel.Update(0.5);

        Assert.Equal(0.5, gamePlay.Time, 10);
        Assert.Equal(0.5, gamePlay.DeltaTime, 10);
        Assert.Equal(0.5, viewModel.Time, 10);
        Assert.Equal(0.5, viewModel.DeltaTime, 10);
    }

    [Fact]
    public void Player_Entity_Appears_Exactly_Once_In_The_Scene()
    {
        var player = new TestEntity(maxHP: 10);
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), player);
        var viewModel = new GamePlayViewModel(gamePlay);

        var playerViewModel = viewModel.Scene.Find(gamePlay.PlayerState.PCEntity);

        Assert.NotNull(playerViewModel);
        Assert.Same(playerViewModel, Assert.Single(viewModel.Scene.Objects));
    }

    [Fact]
    public void Disposing_Stops_Reflecting_The_Scene()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);

        viewModel.Dispose();
        gamePlay.Scene.AddObject(new TestEntity(maxHP: 5));

        // Dispose 会把场景 VM 连同里面的实体 VM 一起放空，之后场景再变也不反应
        Assert.Empty(viewModel.Scene.Objects);
    }

    [Fact]
    public void Advancing_Time_Notifies_Time_And_DeltaTime()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);
        var notified = NotificationRecorder.PropertyNames(viewModel);

        viewModel.Update(0.5);

        // 不钉通知条数：具体 VM 的通知集合不属于基类转发契约。
        Assert.Contains(nameof(GamePlayViewModel.Time), notified);
        Assert.Contains(nameof(GamePlayViewModel.DeltaTime), notified);
    }

    [Fact]
    public void Ignored_Update_Does_Not_Notify()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);
        var notified = NotificationRecorder.PropertyNames(viewModel);

        viewModel.Update(double.NaN);
        viewModel.Update(-1);

        Assert.Empty(notified);
    }

    [Fact]
    public void Switching_The_Scene_Rebuilds_The_Scene_ViewModel()
    {
        var player = new TestEntity(maxHP: 10);
        player.Health.HP = 5;
        var gamePlay = NewTestGamePlay(player);
        var viewModel = new GamePlayViewModel(gamePlay);
        var oldSceneViewModel = viewModel.Scene;
        var oldPlayerViewModel = oldSceneViewModel.Find(player)!;

        // 同一个实体同一时刻只能属于一个场景：换场景前先从旧场景摘下来。
        gamePlay.Scene.RemoveObject(player);
        gamePlay.Scene = NewScene(player);

        Assert.NotSame(oldSceneViewModel, viewModel.Scene);
        Assert.Same(gamePlay.Scene, viewModel.Scene.SourceScene);
        Assert.NotSame(oldPlayerViewModel, viewModel.Scene.Find(player));

        var oldNotified = NotificationRecorder.PropertyNames(oldPlayerViewModel);
        var newNotified = NotificationRecorder.PropertyNames(viewModel.Scene.Find(player)!);
        player.Health.HP = 0;

        // 旧树已被拆干净，新树接着跟
        Assert.Empty(oldNotified);
        Assert.Contains(nameof(EntityViewModel.IsAlive), newNotified);
    }

    [Fact]
    public void Repeating_The_Same_Scene_Does_Not_Rebuild_It()
    {
        var player = new TestEntity(maxHP: 10);
        var gamePlay = NewTestGamePlay(player);
        var viewModel = new GamePlayViewModel(gamePlay);
        var sceneViewModel = viewModel.Scene;
        var playerViewModel = sceneViewModel.Find(player)!;

        // 没真换场景时，点名通知、"全部失效"、以及把同一个场景实例再赋一次，都不该推倒重来
        RaisePropertyChanged(gamePlay, nameof(IGamePlay.Scene));
        RaisePropertyChanged(gamePlay, null);
        gamePlay.Scene = gamePlay.Scene;

        Assert.Same(sceneViewModel, viewModel.Scene);
        Assert.Same(playerViewModel, viewModel.Scene.Find(player));
    }

    [Fact]
    public void Disposing_After_A_Scene_Switch_Releases_The_New_Scene()
    {
        var player = new TestEntity(maxHP: 10);
        player.Health.HP = 5;
        var gamePlay = NewTestGamePlay(player);
        var viewModel = new GamePlayViewModel(gamePlay);

        // 同一个实体同一时刻只能属于一个场景：换场景前先从旧场景摘下来。
        gamePlay.Scene.RemoveObject(player);
        gamePlay.Scene = NewScene(player);
        var playerViewModel = viewModel.Scene.Find(player)!;
        var notified = NotificationRecorder.PropertyNames(playerViewModel);

        viewModel.Dispose();
        player.Health.HP = 3;

        // 换进来的那个场景 VM 也得被 Track 上，Dispose 时才摘得干净
        Assert.Empty(notified);
    }

    [Fact]
    public void Exposes_The_Card_Deck()
    {
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);

        var cardDeck = viewModel.CardDeck;

        Assert.Same(gamePlay.PlayerState.CardDeck, cardDeck.SourceCardDeck);
        Assert.Same(gamePlay.CardDirector, cardDeck.SourceCardDirector);
        Assert.Same(cardDeck, viewModel.CardDeck);
    }

    [Fact]
    public void Disposing_Releases_The_Card_Deck()
    {
        var card = TestCards.New(1);
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), new TestEntity(maxHP: 10));
        gamePlay.PlayerState.CardDeck.AddCard(card, CardPile.Hand);
        var viewModel = new GamePlayViewModel(gamePlay);
        var hand = viewModel.CardDeck.HandPile;
        var cardViewModel = hand[0];
        var notified = NotificationRecorder.PropertyNames(cardViewModel);

        viewModel.Dispose();
        TestCards.RaiseCost(card, 1);

        // Dispose 会沿 Track 链把卡牌区 VM、手牌列表和牌 VM 一起放空
        Assert.Empty(hand);
        Assert.Empty(notified);
    }

    [Fact]
    public void Abandon_Requests_Defeat_Finish_And_Stops_After_Dispose()
    {
        var results = new List<GamePlayResult>();
        var gamePlay = CommonGamePlay.Create(42UL, new TestEntity(maxHP: 10));
        gamePlay.Finishing += results.Add;
        var viewModel = new GamePlayViewModel(gamePlay);

        viewModel.Dispose();
        viewModel.Abandon();
        gamePlay.Update(0.5);
        Assert.Empty(results);

        using var active = new GamePlayViewModel(gamePlay);
        active.Abandon();
        Assert.Empty(results);

        gamePlay.Update(0.25);
        var result = Assert.Single(results);
        Assert.Equal(GamePlayOutcome.Defeat, result.Outcome);
        Assert.Equal(42UL, result.Seed);
        Assert.Equal(0.75, result.ElapsedTime, 10);
    }

    [Fact]
    public void PlayerPosition_Reflects_PCEntity_And_Forwards_Updates()
    {
        var player = new TestEntity(maxHP: 10) { Position = 25.0 };
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), player);
        using var viewModel = new GamePlayViewModel(gamePlay);
        var notified = NotificationRecorder.PropertyNames(viewModel);

        Assert.Equal(25.0, viewModel.PlayerPosition, 10);

        player.Position = 80.5;
        Assert.Equal(80.5, viewModel.PlayerPosition, 10);
        Assert.Contains(nameof(GamePlayViewModel.PlayerPosition), notified);
    }

    [Fact]
    public void PlayerPosition_Forwards_Empty_And_Null_Property_Notifications()
    {
        var player = new TestEntity(maxHP: 10);
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), player);
        using var viewModel = new GamePlayViewModel(gamePlay);
        var notified = NotificationRecorder.PropertyNames(viewModel);

        RaisePropertyChanged(player, "");
        RaisePropertyChanged(player, null);

        Assert.Equal(2, notified.Count(static n => n == nameof(GamePlayViewModel.PlayerPosition)));
    }

    [Fact]
    public void PlayerPosition_Stays_At_Last_Position_After_Death_And_Stops_Notifying_After_Dispose()
    {
        var player = new TestEntity(maxHP: 10) { Position = 42.0 };
        var gamePlay = CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), player);
        var viewModel = new GamePlayViewModel(gamePlay);

        player.Health.HP = 0;
        gamePlay.Update(0.1);

        Assert.DoesNotContain(player, gamePlay.Scene.Objects);
        Assert.Equal(42.0, viewModel.PlayerPosition, 10);

        var notified = NotificationRecorder.PropertyNames(viewModel);
        viewModel.Dispose();
        player.Position = 100.0;

        Assert.Empty(notified);
    }

    [Fact]
    public void CurrentOverlay_Syncs_With_Overlays_Notifies_Before_Dispose_And_Ignores_Wildcard()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = RegKey.From("test", "ov_vm_card");
        var poolKey = RegKey.From("test", "ov_vm_pool");
        var lootKey = RegKey.From("test", "ov_vm_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(12, new TestEntity(maxHP: 10));
        using var viewModel = new GamePlayViewModel(gamePlay);
        Assert.Null(viewModel.CurrentOverlay);

        // 第 1 场战斗结算出叠层。
        var enemy1 = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy1);
        gamePlay.Battle.TryJoinBattle(enemy1, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);
        enemy1.Health.HP = 0;
        gamePlay.Update(0.016);

        var firstOverlay = Assert.IsType<BattleSettlementViewModel>(viewModel.CurrentOverlay);
        Assert.Same(gamePlay.BattleSettlement, firstOverlay.SourceSettlement);

        // 通配通知不应重建叠加层 VM。
        RaisePropertyChanged(gamePlay.Overlays, null);
        RaisePropertyChanged(gamePlay.Overlays, nameof(GamePlayOverlayManager.CurrentOverlay));
        Assert.Same(firstOverlay, viewModel.CurrentOverlay);

        // 关闭时先发 CurrentOverlay 属性通知，再释放旧 VM。
        var sawNullBeforeDispose = false;
        var disposedOnNotify = true;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(GamePlayViewModel.CurrentOverlay)) return;
            if (viewModel.CurrentOverlay is null)
            {
                sawNullBeforeDispose = true;
                disposedOnNotify     = IsViewModelDisposed(firstOverlay);
            }
        };

        firstOverlay.SkipAll();
        Assert.Null(viewModel.CurrentOverlay);
        Assert.True(sawNullBeforeDispose);
        Assert.False(disposedOnNotify);
        Assert.True(IsViewModelDisposed(firstOverlay));

        // 第 2 场战斗结算能重新挂载新的叠加层 VM。
        var enemy2 = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy2);
        gamePlay.Battle.TryJoinBattle(enemy2, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);
        enemy2.Health.HP = 0;
        gamePlay.Update(0.016);

        var secondOverlay = Assert.IsType<BattleSettlementViewModel>(viewModel.CurrentOverlay);
        Assert.NotSame(firstOverlay, secondOverlay);

        // 释放后旧 overlay VM 不会再驱动新结算。
        firstOverlay.SkipAll();
        Assert.Same(secondOverlay, viewModel.CurrentOverlay);
        Assert.True(gamePlay.BattleSettlement.IsActive);

        viewModel.Dispose();
        Assert.Null(viewModel.CurrentOverlay);
        Assert.True(IsViewModelDisposed(secondOverlay));
    }

    private static readonly PropertyInfo IsDisposedProperty =
        typeof(BabelRushR.Mvvm.Infrastructure.ViewModelBase).GetProperty("IsDisposed", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static bool IsViewModelDisposed(BabelRushR.Mvvm.Infrastructure.ViewModelBase vm) =>
        (bool)IsDisposedProperty.GetValue(vm)!;

    /// <summary>
    ///     <c>OnPropertyChanged</c> 是 protected，测试靠反射拿到它来伪造属性通知。
    /// </summary>
    private static readonly MethodInfo RaisePropertyChangedMethod =
        typeof(ObservableObject).GetMethod("OnPropertyChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void RaisePropertyChanged(ObservableObject target, string? propertyName) =>
        RaisePropertyChangedMethod.Invoke(target, [propertyName]);

    private static CommonGamePlay NewTestGamePlay(TestEntity pcEntity) =>
        CommonGamePlay.Create((ulong)Random.Shared.NextInt64(), pcEntity);

    private static CommonScene NewScene(TestEntity entity)
    {
        var scene = new CommonScene();
        scene.AddObject(entity);
        return scene;
    }
}