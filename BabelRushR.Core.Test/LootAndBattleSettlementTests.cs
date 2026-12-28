using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class LootAndBattleSettlementTests
{
    public LootAndBattleSettlementTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    private static RegKey Key(string name) => RegKey.From("test", name);

    [Fact]
    public void Pack_Loader_Registers_CardChoice_And_Composite_LootTables()
    {
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);
        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(
            new PackSpec("loot-pack-e2e")
               .WithFile("/data/loot_tables/tables.toml", """
                                                          [[loot_table]]
                                                          "$type" = "core:card_choice"
                                                          id = "single_card"
                                                          card_pool = "common_pool"
                                                          choice_count = 3
                                                          pick_count = 1
                                                          unique = true

                                                          [[loot_table]]
                                                          "$type" = "core:composite"
                                                          id = "bundle"
                                                          tables = ["single_card", "single_card"]
                                                          """));

        env.Load();

        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var single = Assert.IsType<CardChoiceLootTable>(LootTable.Registry[RegKey.From("loot-pack-e2e", "single_card")]);
        Assert.Equal(RegKey.From("loot-pack-e2e", "common_pool"), single.CardPool);
        Assert.Equal(3, single.ChoiceCount);
        Assert.Equal(1, single.PickCount);
        Assert.True(single.Unique);

        var bundle = Assert.IsType<CompositeLootTable>(LootTable.Registry[RegKey.From("loot-pack-e2e", "bundle")]);
        Assert.Equal(2, bundle.Tables.Count);
        Assert.Same(PlaceHolderLootTable.Instance, LootTable.Fallback);
    }

    [Fact]
    public void EnemyGroupExpression_Deserializes_LootTable_Or_Omitted()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var inline = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"
            loot_table = { "$type" = "core:id", tables = "drop_a" }
            """, options));
        Assert.Equal([RegKey.From("pack", "drop_a")], Assert.IsType<DelayedRecordLootTableExpression>(inline.LootTable).Tables);

        var table = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"

            [loot_table]
            "$type" = "core:id"
            tables = ["drop_a", "other:drop_b"]
            """, options));
        Assert.Equal(
            [RegKey.From("pack", "drop_a"), RegKey.From("other", "drop_b")],
            Assert.IsType<DelayedRecordLootTableExpression>(table.LootTable).Tables);

        var emptyTables = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"
            loot_table = { "$type" = "core:id" }
            """, options));
        Assert.Empty(Assert.IsType<DelayedRecordLootTableExpression>(emptyTables.LootTable).Tables);

        var omitted = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"
            """, options));
        Assert.Null(omitted.LootTable);

        Assert.Throws<TomlException>(() => TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"
            loot_table = "drop_a"
            """, options));

        Assert.Throws<TomlException>(() => TomlSerializer.Deserialize<BabelRushR.Core.Scenery.Objects.ISceneObjectExpression>("""
            type = "core:enemy_group"
            loot_table = { tables = "drop_a" }
            """, options));
    }

    [Fact]
    public void LootTableExpressions_Resolve_Direct_Delayed_Missing_And_Expand_Into_Trigger()
    {
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);
        var directKey = Key("expr_direct");
        var delayedKey = Key("expr_delayed");
        var missingKey = Key("expr_missing");
        var directTable = new CardChoiceLootTable(directKey, Key("pool"));
        var delayedTable = new CardChoiceLootTable(delayedKey, Key("pool"));

        RegistryTestAccessor.SetEntry(LootTable.Registry, delayedKey, delayedTable);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var singleDirectExpr = new RecordLootTableExpression(directTable);
        var multiDirectExpr = new RecordLootTableExpression(directTable, delayedTable);
        var delayedExpr = new DelayedRecordLootTableExpression { Tables = [delayedKey, missingKey] };

        Assert.Equal([directTable], singleDirectExpr.GetLootTables());
        Assert.Equal([directTable, delayedTable], multiDirectExpr.GetLootTables());
        Assert.Equal([delayedTable, PlaceHolderLootTable.Instance], delayedExpr.GetLootTables());

        var directGroup = new EnemyGroupExpression([new(new StubEntityExpression(), 0)], multiDirectExpr);
        var directTrigger = Assert.IsType<EnemyEncounterTriggerObject>(directGroup.CreateObjects().Last().Object);
        Assert.Equal([directTable, delayedTable], directTrigger.LootTables);

        var delayedGroup = new EnemyGroupExpression([new(new StubEntityExpression(), 0)], delayedExpr);
        var delayedTrigger = Assert.IsType<EnemyEncounterTriggerObject>(delayedGroup.CreateObjects().Last().Object);
        Assert.Equal([delayedTable, PlaceHolderLootTable.Instance], delayedTrigger.LootTables);

        var multiGroup = new EnemyGroupExpression(
            [new(new StubEntityExpression(), 0)],
            new MultiLootTableTestExpression(missingTable: PlaceHolderLootTable.Instance, extra: directTable));
        var multiTrigger = Assert.IsType<EnemyEncounterTriggerObject>(multiGroup.CreateObjects().Last().Object);
        Assert.Equal([PlaceHolderLootTable.Instance, directTable], multiTrigger.LootTables);

        var emptyGroup = new EnemyGroupExpression([new(new StubEntityExpression(), 0)]);
        var emptyTrigger = Assert.IsType<EnemyEncounterTriggerObject>(emptyGroup.CreateObjects().Last().Object);
        Assert.Empty(emptyTrigger.LootTables);
    }

    [Fact]
    public void CompositeLootTable_Generates_All_Child_Rewards_And_Throws_On_Cycles()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = Key("lt_card");
        var poolKey = Key("lt_pool");
        var leafKey = Key("lt_leaf");
        var compKey = Key("lt_comp");
        var cycleKey = Key("lt_cycle");

        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, leafKey, new CardChoiceLootTable(leafKey, poolKey, ChoiceCount: 3, PickCount: 2));
        RegistryTestAccessor.SetEntry(LootTable.Registry, compKey, new CompositeLootTable(compKey) { Tables = [leafKey, leafKey] });
        RegistryTestAccessor.SetEntry(LootTable.Registry, cycleKey, new CompositeLootTable(cycleKey) { Tables = [leafKey, cycleKey] });

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(123, new TestEntity(maxHP: 10));
        var rewards = LootTable.Registry[compKey].GenerateRewards(gamePlay).ToList();

        Assert.Equal(2, rewards.Count);
        var first = Assert.IsType<CardChoiceReward>(rewards[0]);
        Assert.Single(first.Choices);
        // PickCount 应钳制到实际抽出的卡牌数。
        Assert.Equal(1, first.PickCount);

        Assert.Throws<InvalidOperationException>(() => LootTable.Registry[cycleKey].GenerateRewards(gamePlay));
        Assert.Throws<InvalidOperationException>(() => LootTable.Registry[cycleKey].GenerateRewards(gamePlay));
    }

    [Fact]
    public void Encounter_Accumulates_LootTables_And_Victory_Opens_Deferred_Settlement_To_Completion()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var c1 = Key("s_c1");
        var c2 = Key("s_c2");
        var poolKey = Key("s_pool");
        var lootAKey = Key("s_loot_a");
        var lootBKey = Key("s_loot_b");

        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, c2, new RecordCardType(c2, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1), new(c2)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootAKey, new CardChoiceLootTable(lootAKey, poolKey, ChoiceCount: 2, PickCount: 1));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootBKey, new CardChoiceLootTable(lootBKey, poolKey, ChoiceCount: 2, PickCount: 2));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var pc = new TestEntity(maxHP: 10) { Position = 0 };
        using var gamePlay = CommonGamePlay.Create(77, pc);

        var enemyA = new TestEntity(maxHP: 5) { Position = 5 };
        var enemyB = new TestEntity(maxHP: 5) { Position = 5 };
        var triggerA = new EnemyEncounterTriggerObject([enemyA], range: 2, [LootTable.Registry[lootAKey]]) { Position = 5 };
        var triggerB = new EnemyEncounterTriggerObject([enemyB], range: 2, [LootTable.Registry[lootBKey]]) { Position = 5 };
        gamePlay.Scene.AddObject(enemyA);
        gamePlay.Scene.AddObject(enemyB);
        gamePlay.Scene.AddObject(triggerA);
        gamePlay.Scene.AddObject(triggerB);

        var trace = new List<string>();
        gamePlay.EventBus.Subscribe<BattleEndedEvent>(e =>
        {
            trace.Add($"ended:{e.Reason}");
            Assert.Empty(gamePlay.Battle.LootTables);
        });
        gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(_ => trace.Add("settlement_started"));
        gamePlay.EventBus.Subscribe<BattleSettlementCompletedEvent>(_ => trace.Add("settlement_completed"));

        pc.Position = 5;
        gamePlay.Update(0.016);

        Assert.Equal(2, gamePlay.Battle.LootTables.Count);

        enemyA.Health.HP = 0;
        enemyB.Health.HP = 0;
        gamePlay.Update(0.016);

        Assert.Equal(["ended:Victory", "settlement_started"], trace);
        Assert.True(gamePlay.BattleSettlement.IsActive);
        Assert.Equal(2, gamePlay.BattleSettlement.PendingRewards.Count);

        // 领取第一份单选奖励，验证入堆的是同一个 ICard 实例。
        var rewardA = Assert.IsType<CardChoiceReward>(gamePlay.BattleSettlement.PendingRewards[0]);
        var chosenA = rewardA.Choices[0];
        Assert.True(gamePlay.BattleSettlement.TryClaimCardChoice(rewardA, chosenA));
        Assert.Single(gamePlay.BattleSettlement.PendingRewards);
        Assert.Contains(chosenA, gamePlay.PlayerState.CardDeck.HandPile.Concat(gamePlay.PlayerState.CardDeck.DrawPile));

        // 领取第二份双选奖励的第一张牌：剩余 1 选 1，结算仍保持开启。
        var rewardB = Assert.IsType<CardChoiceReward>(gamePlay.BattleSettlement.PendingRewards[0]);
        var chosenB = rewardB.Choices[0];
        Assert.Equal(2, rewardB.PickCount);
        Assert.True(gamePlay.BattleSettlement.TryClaimCardChoice(rewardB, chosenB));
        Assert.True(gamePlay.BattleSettlement.IsActive);
        Assert.Contains(chosenB, gamePlay.PlayerState.CardDeck.HandPile.Concat(gamePlay.PlayerState.CardDeck.DrawPile));

        var rewardBNext = Assert.IsType<CardChoiceReward>(gamePlay.BattleSettlement.PendingRewards[0]);
        Assert.Equal(1, rewardBNext.PickCount);
        Assert.Single(rewardBNext.Choices);
        Assert.Same(rewardB.Choices[1], rewardBNext.Choices[0]);
        Assert.True(gamePlay.BattleSettlement.TrySkipReward(rewardBNext));

        Assert.False(gamePlay.BattleSettlement.IsActive);
        Assert.Empty(gamePlay.BattleSettlement.PendingRewards);
        Assert.Contains("settlement_completed", trace);
        Assert.Equal(2, gamePlay.PlayerState.CardDeck.HandPile.Count + gamePlay.PlayerState.CardDeck.DrawPile.Count);
    }

    [Fact]
    public void NonUnique_CardChoiceReward_Removes_Only_The_Chosen_Card_Instance()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = Key("nu_card");
        var poolKey = Key("nu_pool");
        var lootKey = Key("nu_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey, ChoiceCount: 2, PickCount: 2, Unique: false));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(99, new TestEntity(maxHP: 10));
        var enemy = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);

        enemy.Health.HP = 0;
        gamePlay.Update(0.016);

        var reward = Assert.IsType<CardChoiceReward>(Assert.Single(gamePlay.BattleSettlement.PendingRewards));
        Assert.Equal(2, reward.Choices.Length);
        Assert.NotSame(reward.Choices[0], reward.Choices[1]);

        var firstChoice = reward.Choices[0];
        var secondChoice = reward.Choices[1];
        Assert.True(gamePlay.BattleSettlement.TryClaimCardChoice(reward, firstChoice));

        var remaining = Assert.IsType<CardChoiceReward>(Assert.Single(gamePlay.BattleSettlement.PendingRewards));
        Assert.Equal(1, remaining.PickCount);
        Assert.Same(secondChoice, Assert.Single(remaining.Choices));
        Assert.Contains(firstChoice, gamePlay.PlayerState.CardDeck.HandPile.Concat(gamePlay.PlayerState.CardDeck.DrawPile));
    }

    [Fact]
    public void SceneReplacement_Abort_Clears_LootTables_Without_Opening_Settlement()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var c1 = Key("ab_c1");
        var poolKey = Key("ab_pool");
        var lootKey = Key("ab_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(1, new TestEntity(maxHP: 10));
        var enemy = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);

        var started = false;
        gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(_ => started = true);

        gamePlay.Scene = new CommonScene();
        gamePlay.Update(0.016);

        Assert.False(started);
        Assert.False(gamePlay.BattleSettlement.IsActive);
        Assert.Empty(gamePlay.Battle.LootTables);
    }

    [Fact]
    public void Manual_Leave_Or_Removing_Living_Last_Enemy_Aborts_Without_Opening_Settlement()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var c1 = Key("abm_c1");
        var poolKey = Key("abm_pool");
        var lootKey = Key("abm_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(11, new TestEntity(maxHP: 10));
        var started = false;
        gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(_ => started = true);

        var enemyA = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemyA);
        gamePlay.Battle.TryJoinBattle(enemyA, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);
        Assert.True(gamePlay.Battle.TryLeaveBattle(enemyA));
        gamePlay.Update(0.016);
        Assert.False(started);
        Assert.Empty(gamePlay.Battle.LootTables);

        var enemyB = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemyB);
        gamePlay.Battle.TryJoinBattle(enemyB, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);
        Assert.True(gamePlay.Scene.RemoveObject(enemyB));
        gamePlay.Update(0.016);
        Assert.False(started);
        Assert.Empty(gamePlay.Battle.LootTables);
    }

    [Fact]
    public void Mutual_Kill_Does_Not_Open_Battle_Settlement()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var c1 = Key("mk_c1");
        var poolKey = Key("mk_pool");
        var lootKey = Key("mk_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var pc = new TestEntity(maxHP: 5);
        using var gamePlay = CommonGamePlay.Create(2, pc);
        var enemy = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);

        var started = false;
        gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(_ => started = true);

        enemy.Health.HP = 0;
        pc.Health.HP = 0;
        gamePlay.Update(0.016);

        Assert.False(started);
        Assert.False(gamePlay.BattleSettlement.IsActive);
    }

    [Fact]
    public void Complete_Clears_All_Pending_Rewards_And_Publishes_Completed()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var c1 = Key("cmp_c1");
        var poolKey = Key("cmp_pool");
        var lootKey = Key("cmp_loot");
        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        using var gamePlay = CommonGamePlay.Create(3, new TestEntity(maxHP: 10));
        var enemy = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);

        var completedCount = 0;
        gamePlay.EventBus.Subscribe<BattleSettlementCompletedEvent>(_ => completedCount++);

        enemy.Health.HP = 0;
        gamePlay.Update(0.016);

        Assert.True(gamePlay.BattleSettlement.IsActive);
        Assert.Equal(2, gamePlay.BattleSettlement.PendingRewards.Count);

        gamePlay.BattleSettlement.Complete();

        Assert.False(gamePlay.BattleSettlement.IsActive);
        Assert.Empty(gamePlay.BattleSettlement.PendingRewards);
        Assert.Equal(1, completedCount);
    }

    private sealed class StubEntityExpression : IEntityExpression
    {
        public IEnumerable<EntityPlacement> CreateEntities() => [new(new TestEntity(maxHP: 5), 0)];
    }

    private sealed class MultiLootTableTestExpression(ILootTable missingTable, ILootTable extra) : ILootTableExpression
    {
        public IEnumerable<ILootTable> GetLootTables() => [missingTable, extra];
    }
}
