using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class ActionGraphBehaviorTests
{
    private static readonly IEntityActionExpression Idle = new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Idle.ID);
    private static IEntityActionExpression Attack(int value) => new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, value);

    private static (CommonGamePlay GamePlay, TestEntity Player, RecordTypedEntity Enemy) SetupBattle(
        ActionGraphBehaviorType graphType,
        int playerHp = 50,
        int enemyHp = 30,
        ulong seed = 42,
        bool joinBattle = true)
    {
        var gamePlay = TestGamePlay.Assemble(seed: seed);
        var player = new TestEntity(playerHp) { Position = 0 };
        var enemyType = new RecordEntityType(RegKey.From("test", "enemy"), enemyHp, graphType);
        RecordTypedEntity enemy;
        using (RegistryTestAccessor.FreezeTemporarily(EntityActionType.Registry))
        {
            enemy = Assert.IsType<RecordTypedEntity>(enemyType.CreateEntity());
        }
        enemy.Position = 3;

        gamePlay.Scene.AddObject(player);
        gamePlay.Scene.AddObject(enemy);
        if (joinBattle)
        {
            gamePlay.Battle.TryJoinBattle(player, BattleSide.Ally);
            gamePlay.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        }

        return (gamePlay, player, enemy);
    }

    [Fact]
    public void Behavior_Runs_Only_In_Battle_Clears_On_Leave_And_Resets_On_Reenter()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "battle_graph"),
            "first",
            Nodes:
            [
                new("first", 2.0, Attack(3), new FixedActionTransition("second")),
                new("second", 2.0, Attack(9), new FixedActionTransition("first")),
            ]);

        var (gp, player, enemy) = SetupBattle(graph, joinBattle: false);
        enemy.Update(1.0);
        Assert.Null(enemy.PendingAction);

        gp.Battle.TryJoinBattle(player, BattleSide.Ally);
        gp.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        enemy.Update(0.1);
        Assert.NotNull(enemy.PendingAction);
        Assert.Equal(2.0, enemy.PendingAction!.Duration, 6);
        Assert.Equal(2.0, enemy.PendingAction.Remaining, 6); // 刚挂上的那一帧满条出现

        enemy.Update(2.0); // 执行 first(3)，同帧切到 second(9)
        Assert.Equal(47, player.Health.HP);
        Assert.Equal(9, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);

        gp.Battle.TryLeaveBattle(enemy);
        enemy.Update(0.1);
        Assert.Null(enemy.PendingAction);

        gp.Battle.TryJoinBattle(enemy, BattleSide.Enemy);
        enemy.Update(0.1);
        Assert.Equal(3, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void WeightedRandom_Is_Deterministic_For_Same_Seed_And_Respects_NoRepeat_And_MaxConsecutive()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "weighted"),
            "a",
            Nodes:
            [
                new("a", 1.0, Attack(1), new WeightedRandomActionTransition([new("a", 1), new("b", 1)], NoRepeat: true)),
                new("b", 1.0, Attack(2), new WeightedRandomActionTransition([new("a", 1), new("b", 1)], MaxConsecutive: 2)),
            ]);

        List<int> RunSequence(ulong seed)
        {
            var (_, _, enemy) = SetupBattle(graph, seed: seed);
            var seq = new List<int>();
            enemy.Update(0.1);
            for (var i = 0; i < 12; i++)
            {
                seq.Add(((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
                enemy.Update(1.0);
            }
            return seq;
        }

        var run1 = RunSequence(123456);
        var run2 = RunSequence(123456);
        Assert.Equal(run1, run2);

        // 节点 a 开启 NoRepeat，因此不可能连续出现两次 1。
        for (var i = 1; i < run1.Count; i++)
        {
            Assert.False(run1[i] == 1 && run1[i - 1] == 1);
        }

        // 节点 b 开启 MaxConsecutive = 2，因此不可能连续出现三次 2。
        for (var i = 2; i < run1.Count; i++)
        {
            Assert.False(run1[i] == 2 && run1[i - 1] == 2 && run1[i - 2] == 2);
        }
    }

    [Fact]
    public void Conditional_With_Logical_Combinators_And_Stop_Follow_Definition_Order()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "conditional"),
            "start",
            Nodes:
            [
                new("start", 1.0, Idle, new ConditionalActionTransition(
                [
                    new(new AllActionCondition([new HpBelowCondition(Ratio: 0.5), new NotActionCondition(new HpBelowCondition(Value: 20))]), "mid_low"),
                    new(new AnyActionCondition([new HpBelowCondition(Value: 20), new HpBelowCondition(Ratio: 0.8)]), "other"),
                ], Fallback: "end")),
                new("mid_low", 1.0, Attack(10), new StopActionTransition()),
                new("other", 1.0, Attack(5), new StopActionTransition()),
                new("end", 1.0, Attack(1), new StopActionTransition()),
            ]);

        var (_, _, enemyMidLow) = SetupBattle(graph, enemyHp: 100);
        enemyMidLow.Health.HP = 40;
        enemyMidLow.Update(0.1);
        enemyMidLow.Update(1.0);
        Assert.Equal(10, ((IValuedEntityAction)enemyMidLow.PendingAction!.Action).Value.Value);
        enemyMidLow.Update(1.0);
        Assert.Null(enemyMidLow.PendingAction);

        var (_, _, enemyOther) = SetupBattle(graph, enemyHp: 100);
        enemyOther.Health.HP = 15;
        enemyOther.Update(0.1);
        enemyOther.Update(1.0);
        Assert.Equal(5, ((IValuedEntityAction)enemyOther.PendingAction!.Action).Value.Value);

        var (_, _, enemyFallback) = SetupBattle(graph, enemyHp: 100);
        enemyFallback.Update(0.1);
        enemyFallback.Update(1.0);
        Assert.Equal(1, ((IValuedEntityAction)enemyFallback.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void Interrupts_Follow_Three_Tier_Order_Without_Numeric_Priority()
    {
        // 三段同时命中：BeforeGlobal(local=11) > Global(global=22) > AfterGlobal(after=33)
        var allMatchGraph = new ActionGraphBehaviorType(
            RegKey.From("test", "tier_all"),
            "start",
            Nodes:
            [
                new("start", 5.0, Idle, new FixedActionTransition("start"),
                    Interrupts:
                    [
                        new(new HpBelowCondition(Ratio: 0.9), "after_local", AfterGlobal: true),
                        new(new HpBelowCondition(Ratio: 0.9), "before_local", AfterGlobal: false),
                    ]),
                new("before_local", 1.0, Attack(11), new StopActionTransition()),
                new("global_node", 1.0, Attack(22), new StopActionTransition()),
                new("after_local", 1.0, Attack(33), new StopActionTransition()),
            ],
            Interrupts:
            [
                new(new HpBelowCondition(Ratio: 0.9), "global_node"),
            ]);

        var (_, _, enemy1) = SetupBattle(allMatchGraph, enemyHp: 100);
        enemy1.Health.HP = 50;
        enemy1.Update(0.1);
        Assert.Equal(11, ((IValuedEntityAction)enemy1.PendingAction!.Action).Value.Value);

        // 仅 Global 与 AfterGlobal 命中 -> Global 胜出
        var globalVsAfter = allMatchGraph with
        {
            ID = RegKey.From("test", "tier_global"),
            Nodes =
            [
                new("start", 5.0, Idle, new FixedActionTransition("start"),
                    Interrupts:
                    [
                        new(new HpBelowCondition(Ratio: 0.9), "after_local", AfterGlobal: true),
                    ]),
                new("before_local", 1.0, Attack(11), new StopActionTransition()),
                new("global_node", 1.0, Attack(22), new StopActionTransition()),
                new("after_local", 1.0, Attack(33), new StopActionTransition()),
            ]
        };

        var (_, _, enemy2) = SetupBattle(globalVsAfter, enemyHp: 100);
        enemy2.Health.HP = 50;
        enemy2.Update(0.1);
        Assert.Equal(22, ((IValuedEntityAction)enemy2.PendingAction!.Action).Value.Value);

        // Interruptible = false 仅屏蔽 Global，不屏蔽 AfterGlobal 局部规则
        var uninterruptible = globalVsAfter with
        {
            ID = RegKey.From("test", "tier_uninterruptible"),
            Nodes =
            [
                new("start", 5.0, Idle, new FixedActionTransition("start"),
                    Interrupts:
                    [
                        new(new HpBelowCondition(Ratio: 0.9), "after_local", AfterGlobal: true),
                    ],
                    Interruptible: false),
                new("before_local", 1.0, Attack(11), new StopActionTransition()),
                new("global_node", 1.0, Attack(22), new StopActionTransition()),
                new("after_local", 1.0, Attack(33), new StopActionTransition()),
            ]
        };

        var (_, _, enemy3) = SetupBattle(uninterruptible, enemyHp: 100);
        enemy3.Health.HP = 50;
        enemy3.Update(0.1);
        Assert.Equal(33, ((IValuedEntityAction)enemy3.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void Interrupt_TriggerModes_Once_Edge_And_Cooldown_Work()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "modes"),
            "idle_loop",
            Nodes:
            [
                new("idle_loop", 5.0, Idle, new FixedActionTransition("idle_loop")),
                new("once_node", 1.0, Attack(1), new FixedActionTransition("idle_loop")),
                new("edge_node", 1.0, Attack(2), new FixedActionTransition("idle_loop")),
                new("cd_node", 1.0, Attack(3), new FixedActionTransition("idle_loop")),
            ],
            Interrupts:
            [
                new(new HpBelowCondition(Value: 50), "once_node", InterruptTriggerMode.Once),
                new(new HpBelowCondition(Value: 70), "edge_node", InterruptTriggerMode.Edge),
                new(new NotActionCondition(new HpBelowCondition(Value: 90)), "cd_node", InterruptTriggerMode.Cooldown, Cooldown: 3.0),
            ]);

        var (_, _, enemy) = SetupBattle(graph, enemyHp: 100);
        enemy.Health.HP = 80;
        enemy.Update(0.1); // 无规则命中，留在 idle_loop
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // Once 触发（HP 40 同时命中 once 和 edge，once 排在前面先触发）
        enemy.Health.HP = 40;
        enemy.Update(0.1);
        Assert.Equal(1, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0); // once_node 完成回 idle_loop，HP 仍 < 50 但不再触发 once；edge 也已记录为 true
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // Edge 触发：HP 先回到 80 (false)，再跌到 60 (true) 触发上升沿
        enemy.Health.HP = 80;
        enemy.Update(0.1);
        enemy.Health.HP = 60;
        enemy.Update(0.1);
        Assert.Equal(2, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0); // 回 idle_loop，HP 仍为 60，不再重复触发
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // Cooldown 触发与冷却：HP 95 (>= 90) 触发 cd_node
        enemy.Health.HP = 95;
        enemy.Update(0.1);
        Assert.Equal(3, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0); // 剩余冷却 2.0，回 idle_loop 不再触发
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);
        enemy.Update(1.5); // 剩余冷却 0.5，仍不触发
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);
        enemy.Update(0.5); // 冷却归零，重新触发
        Assert.Equal(3, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void External_Cancel_Recovers_By_Advancing_To_Next_Node()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "cancel_recover"),
            "first",
            Nodes:
            [
                new("first", 2.0, Idle, new FixedActionTransition("second")),
                new("second", 2.0, Attack(4), new StopActionTransition()),
            ]);

        var (_, _, enemy) = SetupBattle(graph);
        enemy.Update(0.1);
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        enemy.PendingAction = null;
        enemy.Update(0.1);
        Assert.Equal(4, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void Bake_Validates_Graph_Integrity()
    {
        var badEntry = new ActionGraphBehaviorType(RegKey.From("test", "bad_entry"), "missing", [new("a", 1.0, Idle, new StopActionTransition())]);
        var badTarget = new ActionGraphBehaviorType(RegKey.From("test", "bad_target"), "a", [new("a", 1.0, Idle, new FixedActionTransition("ghost"))]);
        var duplicateId = new ActionGraphBehaviorType(RegKey.From("test", "dup"), "a",
        [
            new("a", 1.0, Idle, new StopActionTransition()),
            new("a", 2.0, Idle, new StopActionTransition()),
        ]);
        var negativeDuration = new ActionGraphBehaviorType(RegKey.From("test", "neg_dur"), "a", [new("a", -1.0, Idle, new StopActionTransition())]);
        var badWeight = new ActionGraphBehaviorType(RegKey.From("test", "bad_weight"), "a",
            [new("a", 1.0, Idle, new WeightedRandomActionTransition([new("a", 0.0)]))]);

        Assert.Throws<InvalidOperationException>(() => badEntry.CreateBehavior());
        Assert.Throws<InvalidOperationException>(() => badTarget.CreateBehavior());
        Assert.Throws<InvalidOperationException>(() => duplicateId.CreateBehavior());
        Assert.Throws<InvalidOperationException>(() => negativeDuration.CreateBehavior());
        Assert.Throws<InvalidOperationException>(() => badWeight.CreateBehavior());
    }
}
