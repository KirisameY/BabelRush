using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.GamePlay.Overlays;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Numeric;
using BabelRushR.Core.Scenery;

using KirisameY.Numeric;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class PlayerMovementTests
{
    private static RegKey Key(string name) => RegKey.From("test", name);

    private static CommonGamePlay NewAdvanceGame(double moveSpeed = PlayerMovement.DefaultSpeed)
    {
        var pc = new RecordEntityType(
            Key("pc"),
            MaxHP: 30,
            ConstantEntityBehaviorTypes.PlayerAdvance).CreateEntity();
        return CommonGamePlay.Create(1UL, pc, moveSpeed: moveSpeed);
    }

    [Fact]
    public void Speed_Uses_Default_Custom_Value_Modifiers_And_Clamps_At_Zero()
    {
        var defaultMovement = new PlayerMovement();
        Assert.Equal(PlayerMovement.DefaultSpeed, defaultMovement.Speed.Value, 6);

        var customMovement = new PlayerMovement(80.0);
        Assert.Equal(80.0, customMovement.Speed.Value, 6);

        var changed = new List<string?>();
        customMovement.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        customMovement.Speed.AddModifier(Modifier.Of(CommonNumericModifyOrder.BaseAdd, static (ref v) => v += 20));
        Assert.Equal(100.0, customMovement.Speed.Value, 6);
        Assert.Contains(nameof(PlayerMovement.Speed), changed);

        customMovement.Speed.AddModifier(Modifier.Of(CommonNumericModifyOrder.BaseAdd, static (ref v) => v -= 500));
        Assert.Equal(0.0, customMovement.Speed.Value, 6);
    }

    [Fact]
    public void Block_Handle_Tracks_ActiveBlocks_And_Double_Dispose_Is_Idempotent()
    {
        var movement = new PlayerMovement();
        var reasonA = Key("reason_a");
        var reasonB = Key("reason_b");

        var h1 = movement.Block(reasonA);
        var h2 = movement.Block(reasonA);
        var h3 = movement.Block(reasonB);

        Assert.True(movement.IsBlocked);
        Assert.Equal(3, movement.BlockCount);
        Assert.Equal(3, movement.ActiveBlocks.Count);
        Assert.Contains(h1, movement.ActiveBlocks);
        Assert.Contains(h2, movement.ActiveBlocks);
        Assert.Contains(h3, movement.ActiveBlocks);
        Assert.Equal(reasonA, h1.Reason);
        Assert.Equal(reasonA, h2.Reason);
        Assert.Equal(reasonB, h3.Reason);
        Assert.False(h1.IsDisposed);

        h1.Dispose();
        h1.Dispose();

        Assert.True(h1.IsDisposed);
        Assert.True(movement.IsBlocked);
        Assert.Equal(2, movement.BlockCount);
        Assert.DoesNotContain(h1, movement.ActiveBlocks);
        Assert.Contains(h2, movement.ActiveBlocks);
        Assert.Contains(h3, movement.ActiveBlocks);

        h2.Dispose();
        h3.Dispose();

        Assert.False(movement.IsBlocked);
        Assert.Equal(0, movement.BlockCount);
        Assert.Empty(movement.ActiveBlocks);
    }

    [Fact]
    public void IsBlocked_Notifies_Only_On_Zero_To_One_And_One_To_Zero_Transitions()
    {
        var movement = new PlayerMovement();
        var changed = new List<string?>();
        movement.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        using (var h1 = movement.Block(Key("first")))
        {
            Assert.Equal(1, changed.Count(static n => n == nameof(PlayerMovement.IsBlocked)));
            Assert.Equal(1, changed.Count(static n => n == nameof(PlayerMovement.BlockCount)));

            using (var h2 = movement.Block(Key("second")))
            {
                Assert.Equal(1, changed.Count(static n => n == nameof(PlayerMovement.IsBlocked)));
                Assert.Equal(2, changed.Count(static n => n == nameof(PlayerMovement.BlockCount)));
            }

            Assert.Equal(1, changed.Count(static n => n == nameof(PlayerMovement.IsBlocked)));
            Assert.Equal(3, changed.Count(static n => n == nameof(PlayerMovement.BlockCount)));
        }

        Assert.Equal(2, changed.Count(static n => n == nameof(PlayerMovement.IsBlocked)));
        Assert.Equal(4, changed.Count(static n => n == nameof(PlayerMovement.BlockCount)));
    }

    [Fact]
    public void PlayerAdvance_Is_Registered_And_Advances_Only_Unblocked_Live_PCEntity()
    {
        using var _freeze = RegistryTestAccessor.FreezeTemporarily(EntityBehaviorType.Registry);
        Assert.Same(
            ConstantEntityBehaviorTypes.PlayerAdvance,
            EntityBehaviorType.Registry[RegKey.From("core", "player_advance")]);

        using var game = NewAdvanceGame(moveSpeed: 100.0);
        var pc = game.PlayerState.PCEntity;

        game.Update(0.5);
        Assert.Equal(50.0, pc.Position, 6);

        // 阻塞时停止推进。
        using (var block = game.PlayerState.Movement.Block(Key("hold")))
        {
            game.Update(1.0);
            Assert.Equal(50.0, pc.Position, 6);
        }

        game.Update(0.25);
        Assert.Equal(75.0, pc.Position, 6);

        // 非 PC 实体即使挂载同样行为也不应推进。
        var bystander = new RecordEntityType(
            Key("bystander"),
            MaxHP: 10,
            ConstantEntityBehaviorTypes.PlayerAdvance).CreateEntity();
        bystander.Position = 10.0;
        game.Scene.AddObject(bystander);
        game.Update(0.5);
        Assert.Equal(10.0, bystander.Position, 6);
        Assert.Equal(125.0, pc.Position, 6);

        // 速度为 0 时不推进。
        game.PlayerState.Movement.Speed.AddModifier(
            Modifier.Of(CommonNumericModifyOrder.BaseAdd, static (ref v) => v -= 1000));
        game.Update(1.0);
        Assert.Equal(125.0, pc.Position, 6);

        // 恢复速度并验证直接调用 behavior 时的守卫条件。
        var behavior = ConstantEntityBehaviorTypes.PlayerAdvance.CreateBehavior();
        var detached = new RecordEntityType(Key("detached"), MaxHP: 10).CreateEntity();
        behavior.Update(detached, 1.0);
        Assert.Equal(0.0, detached.Position, 6);

        game.PlayerState.Movement.Speed.AddModifier(
            Modifier.Of(CommonNumericModifyOrder.FinalAdd, static (ref v) => v += 100));
        behavior.Update(pc, 0.0);
        behavior.Update(pc, -1.0);
        behavior.Update(pc, double.NaN);
        Assert.Equal(125.0, pc.Position, 6);

        pc.Health.HP = 0;
        behavior.Update(pc, 1.0);
        Assert.Equal(125.0, pc.Position, 6);
    }

    [Fact]
    public void Battle_Blocks_Movement_And_Victory_Without_Loot_Resumes_Immediately()
    {
        using var game = NewAdvanceGame(moveSpeed: 100.0);
        var pc = game.PlayerState.PCEntity;
        var enemy = new TestEntity(maxHP: 10) { Position = 120.0 };
        var trigger = new EnemyEncounterTriggerObject([enemy], range: 20.0) { Position = 120.0 };
        game.Scene.AddObject(enemy);
        game.Scene.AddObject(trigger);

        // 第 1 帧前进到 100，触发器范围 [100, 140]，同帧 Scene.Update 触发入战并挂上阻挡。
        game.Update(1.0);
        Assert.Equal(100.0, pc.Position, 6);
        Assert.True(game.Battle.IsInBattle);
        Assert.True(game.PlayerState.Movement.IsBlocked);
        Assert.Equal([BattleMovementBlockLogic.BlockReason], game.PlayerState.Movement.ActiveBlocks.Select(static h => h.Reason));

        // 战斗期间停步。
        game.Update(2.0);
        Assert.Equal(100.0, pc.Position, 6);

        // 击杀敌人且无掉落表：帧末清扫并退出战斗，解除阻挡。
        enemy.Health.HP = 0;
        game.Update(0.5);
        Assert.Equal(100.0, pc.Position, 6);
        Assert.False(game.Battle.IsInBattle);
        Assert.False(game.PlayerState.Movement.IsBlocked);

        // 下一帧恢复前进。
        game.Update(0.5);
        Assert.Equal(150.0, pc.Position, 6);
    }

    [Fact]
    public void Victory_With_Loot_Hands_Off_Block_To_Settlement_Without_Leaking_A_Frame()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = Key("reward_card");
        var poolKey = Key("reward_pool");
        var lootKey = Key("reward_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey, ChoiceCount: 1, PickCount: 1));

        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var game = NewAdvanceGame(moveSpeed: 100.0);
        var pc = game.PlayerState.PCEntity;
        var enemy = new TestEntity(maxHP: 10) { Position = 100.0 };
        var trigger = new EnemyEncounterTriggerObject([enemy], range: 10.0, [LootTable.Registry[lootKey]]) { Position = 100.0 };
        game.Scene.AddObject(enemy);
        game.Scene.AddObject(trigger);

        game.Update(1.0);
        Assert.True(game.Battle.IsInBattle);
        Assert.Equal([BattleMovementBlockLogic.BlockReason], game.PlayerState.Movement.ActiveBlocks.Select(static h => h.Reason));

        // 击杀有掉落表的敌人：同帧 DrainDeferredActions 内完成战斗阻挡 -> 结算阻挡无缝交接。
        enemy.Health.HP = 0;
        game.Update(0.5);
        Assert.False(game.Battle.IsInBattle);
        Assert.True(game.BattleSettlement.IsActive);
        Assert.Same(game.BattleSettlement, game.Overlays.CurrentOverlay);
        Assert.True(game.PlayerState.Movement.IsBlocked);
        Assert.Equal([BattleSettlement.MovementBlockReason], game.PlayerState.Movement.ActiveBlocks.Select(static h => h.Reason));

        // 结算期间保持停止，不会偷走一帧移动。
        game.Update(1.0);
        Assert.Equal(100.0, pc.Position, 6);

        // 重复发布 GamePlayOverlayOpenedEvent 不应泄漏阻挡计数。
        game.EventBus.Publish(new GamePlayOverlayOpenedEvent(game.BattleSettlement));
        Assert.Equal(1, game.PlayerState.Movement.BlockCount);

        // 完成结算后关闭叠加层、解除阻挡并恢复前进。
        game.BattleSettlement.Complete();
        Assert.False(game.BattleSettlement.IsActive);
        Assert.Null(game.Overlays.CurrentOverlay);
        Assert.False(game.PlayerState.Movement.IsBlocked);

        game.Update(0.5);
        Assert.Equal(150.0, pc.Position, 6);
    }

    [Fact]
    public void GamePlay_Dispose_Releases_Battle_And_Overlay_Blocks_And_Stays_Inert()
    {
        var game = NewAdvanceGame();
        var overlay = new BlockingOverlay(RegKey.From("test", "overlay_block"));

        game.EventBus.Publish(new BattleStartedEvent());
        game.Overlays.TryOpen(overlay);
        Assert.Equal(2, game.PlayerState.Movement.BlockCount);
        Assert.True(game.PlayerState.Movement.IsBlocked);

        game.Dispose();

        Assert.Equal(0, game.PlayerState.Movement.BlockCount);
        Assert.False(game.PlayerState.Movement.IsBlocked);

        game.EventBus.Publish(new BattleStartedEvent());
        game.EventBus.Publish(new GamePlayOverlayOpenedEvent(overlay));
        Assert.Equal(0, game.PlayerState.Movement.BlockCount);
        Assert.False(game.PlayerState.Movement.IsBlocked);
    }

    private sealed class BlockingOverlay(RegKey reason) : IGamePlayOverlay
    {
        public RegKey? MovementBlockReason => reason;
    }
}
