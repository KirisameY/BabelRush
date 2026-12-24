using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

[Collection("Registry")]
public class BattleSettlementViewModelTests
{
    private static RegKey Key(string name) => RegKey.From("test", name);

    private static (CommonGamePlay GamePlay, GamePlayViewModel ViewModel) SetupSettlementWithTwoRewards()
    {
        var c1 = Key("bs_c1");
        var c2 = Key("bs_c2");
        var c3 = Key("bs_c3");
        var poolKey = Key("bs_pool");
        var lootSingleKey = Key("bs_loot_single");
        var lootMultiKey = Key("bs_loot_multi");

        RegistryTestAccessor.SetEntry(CardType.Registry, c1, new RecordCardType(c1, 1, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, c2, new RecordCardType(c2, 2, []));
        RegistryTestAccessor.SetEntry(CardType.Registry, c3, new RecordCardType(c3, 3, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(c1), new(c2), new(c3)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootSingleKey, new CardChoiceLootTable(lootSingleKey, poolKey, ChoiceCount: 3, PickCount: 1));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootMultiKey, new CardChoiceLootTable(lootMultiKey, poolKey, ChoiceCount: 3, PickCount: 2));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var gamePlay = CommonGamePlay.Create(2026, new TestEntity(maxHP: 10));
        var viewModel = new GamePlayViewModel(gamePlay);

        var enemy = new TestEntity(maxHP: 5);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootSingleKey]);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootMultiKey]);
        enemy.Health.HP = 0;
        gamePlay.Update(0.016);

        return (gamePlay, viewModel);
    }

    [Fact]
    public void Rewards_Use_Created_Card_Instances_And_SubView_Skip_Returns_To_Overview_Keeping_Reward()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var (gamePlay, gameVm) = SetupSettlementWithTwoRewards();
        using var _gp = gamePlay;
        using var _vm = gameVm;

        var settlementVm = Assert.IsType<BattleSettlementViewModel>(gameVm.CurrentOverlay);
        Assert.Null(settlementVm.ActiveReward);
        Assert.Equal(2, settlementVm.Rewards.Count);

        var singleCore = Assert.IsType<CardChoiceReward>(gamePlay.BattleSettlement.PendingRewards[0]);
        var singleVm = Assert.IsType<CardChoiceRewardViewModel>(settlementVm.Rewards[0]);
        Assert.Equal(singleCore.Choices.Length, singleVm.Choices.Count);
        for (var i = 0; i < singleCore.Choices.Length; i++)
            Assert.Same(singleCore.Choices[i], singleVm.Choices[i].Card.SourceCard);

        singleVm.Open();
        Assert.Same(singleVm, settlementVm.ActiveReward);

        // 子视图 Skip 只返回总览，不删除该奖励。
        singleVm.Skip();
        Assert.Null(settlementVm.ActiveReward);
        Assert.Equal(2, settlementVm.Rewards.Count);
        Assert.Same(singleVm, settlementVm.Rewards[0]);
    }

    [Fact]
    public void MultiPick_Replace_Seamlessly_Updates_ActiveReward_And_Disposes_Old_Reward_Vm()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var (gamePlay, gameVm) = SetupSettlementWithTwoRewards();
        using var _gp = gamePlay;
        using var _vm = gameVm;

        var settlementVm = Assert.IsType<BattleSettlementViewModel>(gameVm.CurrentOverlay);
        var multiVm = Assert.IsType<CardChoiceRewardViewModel>(settlementVm.Rewards[1]);
        var firstOption = multiVm.Choices[0];
        var firstCard = firstOption.Card;
        var notifiedCard = NotificationRecorder.PropertyNames(firstCard);

        settlementVm.OpenReward(multiVm);
        Assert.Same(multiVm, settlementVm.ActiveReward);

        firstOption.Choose();

        // 多选领第一张后无缝替换为剩余 1 选 2，旧 VM 与旧子 CardViewModel 被释放。
        var replacedVm = Assert.IsType<CardChoiceRewardViewModel>(settlementVm.ActiveReward);
        Assert.NotSame(multiVm, replacedVm);
        Assert.Same(replacedVm, settlementVm.Rewards[1]);
        Assert.Equal(1, replacedVm.PickCount);
        Assert.Equal(2, replacedVm.ChoiceCount);
        Assert.Empty(multiVm.Choices);
        Assert.Contains(firstCard.SourceCard, gamePlay.PlayerState.CardDeck.HandPile.Concat(gamePlay.PlayerState.CardDeck.DrawPile));

        TestCards.RaiseCost(firstCard.SourceCard, 1);
        Assert.Empty(notifiedCard);

        // 释放后的旧选项再调 Choose 不应再次触发领牌。
        var deckCountBefore = gamePlay.PlayerState.CardDeck.HandPile.Count + gamePlay.PlayerState.CardDeck.DrawPile.Count;
        firstOption.Choose();
        Assert.Equal(deckCountBefore, gamePlay.PlayerState.CardDeck.HandPile.Count + gamePlay.PlayerState.CardDeck.DrawPile.Count);

        // 此时点子视图 Skip 返回总览，仍保留剩余 1 次选择。
        replacedVm.Skip();
        Assert.Null(settlementVm.ActiveReward);
        Assert.Equal(2, settlementVm.Rewards.Count);
        Assert.Equal(1, Assert.IsType<CardChoiceRewardViewModel>(settlementVm.Rewards[1]).PickCount);
    }

    [Fact]
    public void Claiming_Last_Or_SkipAll_Closes_Overlay_Disposes_Tree_And_Ignores_Commands_After_Dispose()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var (gamePlay, gameVm) = SetupSettlementWithTwoRewards();
        using var _gp = gamePlay;
        using var _vm = gameVm;

        var settlementVm = Assert.IsType<BattleSettlementViewModel>(gameVm.CurrentOverlay);
        var singleVm = Assert.IsType<CardChoiceRewardViewModel>(settlementVm.Rewards[0]);
        var multiVm = Assert.IsType<CardChoiceRewardViewModel>(settlementVm.Rewards[1]);

        settlementVm.SkipAll();

        Assert.Null(gameVm.CurrentOverlay);
        Assert.False(gamePlay.BattleSettlement.IsActive);
        Assert.Empty(settlementVm.Rewards);
        Assert.Empty(singleVm.Choices);
        Assert.Empty(multiVm.Choices);

        // 释放后再调用命令应静默忽略。
        var openCount = 0;
        var closeCount = 0;
        singleVm.OpenRequested += () => openCount++;
        singleVm.CloseRequested += () => closeCount++;
        singleVm.Open();
        singleVm.Skip();
        settlementVm.OpenReward(singleVm);
        settlementVm.CloseActiveReward();
        settlementVm.SkipAll();
        Assert.Equal(0, openCount);
        Assert.Equal(0, closeCount);
        Assert.Null(settlementVm.ActiveReward);
    }
}
