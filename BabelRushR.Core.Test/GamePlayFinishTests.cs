using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class GamePlayFinishTests
{
    private static RegKey Key(string key) => RegKey.From("finish_test", key);

    [Fact]
    public void RequestFinish_Raises_At_End_Of_Update_After_PlayerState_Scene_And_Defer()
    {
        var trace = new List<string>();
        var results = new List<GamePlayResult>();
        CommonGamePlay? gamePlay = null;
        var pc = new TestEntity(maxHP: 10)
        {
            DoUpdateCallback = _ => trace.Add($"scene:ap={gamePlay!.PlayerState.AP}"),
        };
        gamePlay = CommonGamePlay.Create(12345UL, pc, maxAP: 4, apRegeneration: 4.0);
        using var _ = gamePlay;
        gamePlay.Defer(() => trace.Add("defer"));
        gamePlay.Finishing += r =>
        {
            trace.Add($"finishing:{r.Outcome}");
            results.Add(r);
        };

        gamePlay.RequestFinish(GamePlayOutcome.Victory);
        Assert.Empty(results);
        Assert.Empty(trace);

        gamePlay.Update(0.25);

        var result = Assert.Single(results);
        Assert.Equal(GamePlayOutcome.Victory, result.Outcome);
        Assert.Equal(12345UL, result.Seed);
        Assert.Equal(0.25, result.ElapsedTime, 10);
        Assert.Equal(["scene:ap=1", "defer", "finishing:Victory"], trace);
    }

    [Fact]
    public void RequestFinish_Inside_Defer_Raises_At_End_Of_Same_Frame()
    {
        var trace = new List<string>();
        GamePlayResult? captured = null;
        using var gamePlay = CommonGamePlay.Create(77UL, new TestEntity(maxHP: 10));

        gamePlay.Finishing += r =>
        {
            trace.Add("finishing");
            captured = r;
        };
        gamePlay.Defer(() =>
        {
            trace.Add("defer:before_request");
            gamePlay.RequestFinish(GamePlayOutcome.Defeat);
            gamePlay.Defer(() => trace.Add("defer:chained"));
            trace.Add("defer:after_request");
        });

        gamePlay.Update(0.5);

        Assert.Equal(["defer:before_request", "defer:after_request", "defer:chained", "finishing"], trace);
        Assert.Equal(new GamePlayResult(GamePlayOutcome.Defeat, 77UL, 0.5), captured);
    }

    [Fact]
    public void RequestFinish_Locks_First_Outcome_And_Raises_At_Most_Once()
    {
        var results = new List<GamePlayResult>();
        using var gamePlay = CommonGamePlay.Create(9UL, new TestEntity(maxHP: 10));
        gamePlay.Finishing += results.Add;

        gamePlay.RequestFinish(GamePlayOutcome.Victory);
        gamePlay.RequestFinish(GamePlayOutcome.Defeat);
        gamePlay.Update(0.1);

        gamePlay.RequestFinish(GamePlayOutcome.Defeat);
        gamePlay.Update(0.2);

        var result = Assert.Single(results);
        Assert.Equal(GamePlayOutcome.Victory, result.Outcome);
        Assert.Equal(0.1, result.ElapsedTime, 10);
    }

    [Fact]
    public void Dispose_Clears_Pending_Finish_And_Ignores_Subsequent_Requests()
    {
        var raised = false;
        var gamePlay = CommonGamePlay.Create(1UL, new TestEntity(maxHP: 10));
        gamePlay.Finishing += _ => raised = true;

        gamePlay.RequestFinish(GamePlayOutcome.Victory);
        gamePlay.Dispose();
        gamePlay.RequestFinish(GamePlayOutcome.Defeat);
        gamePlay.Update(0.5);

        Assert.False(raised);
    }

    [Fact]
    public void PlayerDefeatLogic_Requests_Defeat_When_PC_Dies_And_Skips_BattleSettlement_On_Mutual_Death()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loot = RegistryTestAccessor.IsolateEntries(LootTable.Registry);

        var cardKey = Key("c1");
        var poolKey = Key("p1");
        var lootKey = Key("l1");
        RegistryTestAccessor.SetEntry(CardType.Registry, cardKey, new RecordCardType(cardKey, 1, []));
        RegistryTestAccessor.SetEntry(CardPool.Registry, poolKey, new ExplicitCardPool(poolKey, [new(cardKey)]));
        RegistryTestAccessor.SetEntry(LootTable.Registry, lootKey, new CardChoiceLootTable(lootKey, poolKey));

        using var _freezeCards = RegistryTestAccessor.FreezeTemporarily(CardType.Registry);
        using var _freezePools = RegistryTestAccessor.FreezeTemporarily(CardPool.Registry);
        using var _freezeLoot = RegistryTestAccessor.FreezeTemporarily(LootTable.Registry);

        var pc = new TestEntity(maxHP: 5);
        var enemy = new TestEntity(maxHP: 5);
        using var gamePlay = CommonGamePlay.Create(55UL, pc);
        gamePlay.Scene.AddObject(enemy);
        gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        gamePlay.Battle.AddLootTable(LootTable.Registry[lootKey]);

        var settlementStarted = false;
        var results = new List<GamePlayResult>();
        gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(_ => settlementStarted = true);
        gamePlay.Finishing += results.Add;

        enemy.Health.HP = 0;
        pc.Health.HP = 0;
        Assert.Empty(results);

        gamePlay.Update(0.25);

        Assert.False(settlementStarted);
        Assert.False(gamePlay.BattleSettlement.IsActive);
        var result = Assert.Single(results);
        Assert.Equal(GamePlayOutcome.Defeat, result.Outcome);
        Assert.Equal(55UL, result.Seed);
        Assert.Equal(0.25, result.ElapsedTime, 10);
    }
}
