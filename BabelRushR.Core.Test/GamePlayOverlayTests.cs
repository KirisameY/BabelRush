using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.GamePlay.Overlays;
using BabelRushR.Core.Loot;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class GamePlayOverlayTests
{
    private static RegKey Key(string name) => RegKey.From("test", name);

    [Fact]
    public void Stack_Open_Close_Order_And_Notifications_Work_As_Expected()
    {
        using var game = CommonGamePlay.Create(1, new TestEntity(maxHP: 10));
        var trace = new List<string>();
        var a = new RecordingOverlay("A", trace);
        var b = new RecordingOverlay("B", trace);

        game.Overlays.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(GamePlayOverlayManager.CurrentOverlay))
                trace.Add($"prop:Current={(game.Overlays.CurrentOverlay as RecordingOverlay)?.Name ?? "null"}");
            else if (e.PropertyName == nameof(GamePlayOverlayManager.HasOverlay))
                trace.Add($"prop:Has={game.Overlays.HasOverlay}");
        };
        game.EventBus.Subscribe<GamePlayOverlayOpenedEvent>(e =>
            trace.Add($"event:opened:{((RecordingOverlay)e.Overlay).Name}"));
        game.EventBus.Subscribe<GamePlayOverlayClosedEvent>(e =>
            trace.Add($"event:closed:{((RecordingOverlay)e.Overlay).Name}"));

        Assert.False(game.Overlays.HasOverlay);
        Assert.Null(game.Overlays.CurrentOverlay);

        Assert.True(game.Overlays.TryOpen(a));
        // 重复开启同一叠加层应幂等返回 false。
        Assert.False(game.Overlays.TryOpen(a));
        Assert.True(game.Overlays.TryOpen(b));
        Assert.True(game.Overlays.Contains(a));
        Assert.True(game.Overlays.Contains(b));
        Assert.Same(b, game.Overlays.CurrentOverlay);

        // 移除非栈顶叠加层不应通知 CurrentOverlay 或 HasOverlay。
        Assert.True(game.Overlays.TryClose(a));
        Assert.False(game.Overlays.TryClose(a));
        Assert.Same(b, game.Overlays.CurrentOverlay);
        Assert.True(game.Overlays.HasOverlay);

        Assert.True(game.Overlays.TryClose(b));
        Assert.Null(game.Overlays.CurrentOverlay);
        Assert.False(game.Overlays.HasOverlay);

        Assert.Equal(
        [
            "open:A", "prop:Current=A", "prop:Has=True", "event:opened:A",
            "open:B", "prop:Current=B", "event:opened:B",
            "close:A", "event:closed:A",
            "close:B", "prop:Current=null", "prop:Has=False", "event:closed:B",
        ], trace);
    }

    [Fact]
    public void Blocking_Overlays_Track_Independent_Movement_Block_Handles()
    {
        using var game = CommonGamePlay.Create(2, new TestEntity(maxHP: 10));
        var reasonA = Key("overlay_a");
        var reasonB = Key("overlay_b");
        var a = new RecordingOverlay("A", [], reasonA);
        var b = new RecordingOverlay("B", [], reasonB);
        var passive = new RecordingOverlay("P", []);

        Assert.True(game.Overlays.TryOpen(passive));
        Assert.False(game.PlayerState.Movement.IsBlocked);

        Assert.True(game.Overlays.TryOpen(a));
        Assert.True(game.Overlays.TryOpen(b));
        Assert.Equal(2, game.PlayerState.Movement.BlockCount);

        Assert.True(game.Overlays.TryClose(a));
        Assert.Equal(1, game.PlayerState.Movement.BlockCount);
        Assert.Equal([reasonB], game.PlayerState.Movement.ActiveBlocks.Select(static h => h.Reason));

        Assert.True(game.Overlays.TryClose(b));
        Assert.False(game.PlayerState.Movement.IsBlocked);
        Assert.True(game.Overlays.TryClose(passive));
    }

    [Fact]
    public void GamePlay_Dispose_Closes_Overlays_In_Reverse_Order_And_Rejects_New_Opens()
    {
        var trace = new List<string>();
        var game = CommonGamePlay.Create(3, new TestEntity(maxHP: 10));
        var a = new RecordingOverlay("A", trace, Key("disp_a"));
        var b = new RecordingOverlay("B", trace, Key("disp_b"));

        Assert.True(game.Overlays.TryOpen(a));
        Assert.True(game.Overlays.TryOpen(b));
        trace.Clear();

        game.Dispose();

        Assert.Equal(["close:B", "close:A"], trace);
        Assert.Empty(game.Overlays.Stack);
        Assert.Null(game.Overlays.CurrentOverlay);
        Assert.False(game.Overlays.HasOverlay);
        Assert.False(game.PlayerState.Movement.IsBlocked);
        Assert.False(game.Overlays.TryOpen(new RecordingOverlay("C", trace)));
    }

    [Fact]
    public void External_TryClose_On_BattleSettlement_Finalizes_Rewards_And_Publishes_Completed()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = Key("ov_card");
        var poolKey = Key("ov_pool");
        var lootKey = Key("ov_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var game = CommonGamePlay.Create(4, new TestEntity(maxHP: 10));
        var enemy = new TestEntity(maxHP: 5);
        game.Scene.AddObject(enemy);
        game.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        game.Battle.AddLootTable(LootTable.Registry[lootKey]);

        var completed = 0;
        game.EventBus.Subscribe<BattleSettlementCompletedEvent>(_ => completed++);

        enemy.Health.HP = 0;
        game.Update(0.016);

        Assert.True(game.BattleSettlement.IsActive);
        Assert.True(game.Overlays.Contains(game.BattleSettlement));

        Assert.True(game.Overlays.TryClose(game.BattleSettlement));

        Assert.False(game.BattleSettlement.IsActive);
        Assert.Empty(game.BattleSettlement.PendingRewards);
        Assert.False(game.Overlays.Contains(game.BattleSettlement));
        Assert.False(game.PlayerState.Movement.IsBlocked);
        Assert.Equal(1, completed);
    }

    private sealed class RecordingOverlay(string name, List<string> trace, RegKey? blockReason = null) : IGamePlayOverlay
    {
        public string Name => name;

        public RegKey? MovementBlockReason => blockReason;

        void IGamePlayOverlay.OnOpened(IGamePlay gamePlay) => trace.Add($"open:{name}");

        void IGamePlayOverlay.OnClosed(IGamePlay gamePlay) => trace.Add($"close:{name}");
    }
}
