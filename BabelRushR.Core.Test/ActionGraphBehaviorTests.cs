using BabelRushR.Core.Battle;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Actions;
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
    private static readonly EntityActionEntry Idle = new(ConstantEntityActionTypes.Idle.ID);
    private static EntityActionEntry Attack(int value) => new(ConstantEntityActionTypes.Attack.ID, value);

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
    public void OnlyInBattle_Waits_For_Battle_Clears_On_Leave_And_Respects_ResetOnLeaveBattle()
    {
        var resetGraph = new ActionGraphBehaviorType(
            RegKey.From("test", "reset_graph"),
            "first",
            Nodes:
            [
                new("first", 2.0, Attack(3), new FixedActionTransition("second")),
                new("second", 2.0, Attack(9), new FixedActionTransition("first")),
            ],
            OnlyInBattle: true,
            ResetOnLeaveBattle: true);

        var (gp, player, enemy) = SetupBattle(resetGraph, joinBattle: false);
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

        // ResetOnLeaveBattle = false 时保留进度到 second
        var keepGraph = resetGraph with { ID = RegKey.From("test", "keep_graph"), ResetOnLeaveBattle = false };
        var (gp2, player2, enemy2) = SetupBattle(keepGraph);
        enemy2.Update(0.1); // 进入 first
        enemy2.Update(2.0); // 执行 first，切到 second
        Assert.Equal(9, ((IValuedEntityAction)enemy2.PendingAction!.Action).Value.Value);

        gp2.Battle.TryLeaveBattle(enemy2);
        enemy2.Update(0.1);
        Assert.Null(enemy2.PendingAction);

        gp2.Battle.TryJoinBattle(enemy2, BattleSide.Enemy);
        enemy2.Update(0.1); // 外部取消恢复 -> 走 second.Next -> first
        Assert.NotNull(enemy2.PendingAction);
        Assert.Equal(3, ((IValuedEntityAction)enemy2.PendingAction!.Action).Value.Value);
    }

    [Fact]
    public void Sequence_Supports_Looping_And_NonLooping_Stop()
    {
        var loopGraph = new ActionGraphBehaviorType(
            RegKey.From("test", "seq_loop"),
            "hub",
            Nodes:
            [
                new("hub", 1.0, Attack(1), new SequenceActionTransition(["a", "b"], Loop: true)),
                new("a", 1.0, Attack(2), new FixedActionTransition("hub")),
                new("b", 1.0, Attack(5), new FixedActionTransition("hub")),
            ]);

        var (_, player, enemy) = SetupBattle(loopGraph);
        var values = new List<int>();
        void RecordCurrent() => values.Add(((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);

        enemy.Update(0.1); RecordCurrent(); // hub(1)
        enemy.Update(1.0); RecordCurrent(); // a(2)
        enemy.Update(1.0); RecordCurrent(); // hub(1)
        enemy.Update(1.0); RecordCurrent(); // b(5)
        enemy.Update(1.0); RecordCurrent(); // hub(1)
        enemy.Update(1.0); RecordCurrent(); // a(2) (loop)

        Assert.Equal([1, 2, 1, 5, 1, 2], values);
        Assert.Equal(50 - (1 + 2 + 1 + 5 + 1), player.Health.HP);

        var onceGraph = new ActionGraphBehaviorType(
            RegKey.From("test", "seq_once"),
            "hub",
            Nodes:
            [
                new("hub", 1.0, Attack(1), new SequenceActionTransition(["a"], Loop: false)),
                new("a", 1.0, Attack(2), new FixedActionTransition("hub")),
            ]);

        var (_, _, enemy2) = SetupBattle(onceGraph);
        enemy2.Update(0.1); // hub
        enemy2.Update(1.0); // a
        enemy2.Update(1.0); // hub
        enemy2.Update(1.0); // sequence exhausted -> stop

        Assert.Null(enemy2.PendingAction);
        enemy2.Update(5.0);
        Assert.Null(enemy2.PendingAction);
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
    public void Conditional_And_Stop_Transitions_Follow_Definition_Order()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "conditional"),
            "start",
            Nodes:
            [
                new("start", 1.0, Idle, new ConditionalActionTransition(
                [
                    new(new HpBelowCondition(Ratio: 0.5), "low"),
                    new(new HpBelowCondition(Ratio: 0.8), "mid"),
                ], Fallback: "end")),
                new("low", 1.0, Attack(10), new StopActionTransition()),
                new("mid", 1.0, Attack(5), new StopActionTransition()),
                new("end", 1.0, Attack(1), new StopActionTransition()),
            ]);

        var (_, _, enemyMid) = SetupBattle(graph, enemyHp: 100);
        enemyMid.Health.HP = 70;
        enemyMid.Update(0.1);
        enemyMid.Update(1.0);
        Assert.Equal(5, ((IValuedEntityAction)enemyMid.PendingAction!.Action).Value.Value);
        enemyMid.Update(1.0);
        Assert.Null(enemyMid.PendingAction);

        var (_, _, enemyLow) = SetupBattle(graph, enemyHp: 100);
        enemyLow.Health.HP = 40;
        enemyLow.Update(0.1);
        enemyLow.Update(1.0);
        Assert.Equal(10, ((IValuedEntityAction)enemyLow.PendingAction!.Action).Value.Value);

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
    public void Interrupt_TriggerModes_Once_Edge_Cooldown_And_AllowSelfRetrigger_Work()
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
                new(new ShieldBelowCondition(Value: 1), "edge_node", InterruptTriggerMode.Edge),
                new(new HasShieldCondition(Min: 10), "cd_node", InterruptTriggerMode.Cooldown, Cooldown: 3.0),
            ]);

        var (_, _, enemy) = SetupBattle(graph, enemyHp: 100);
        enemy.Health.Shield = 5;
        enemy.Update(0.1); // 无规则命中，留在 idle_loop
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // Once 触发
        enemy.Health.HP = 40;
        enemy.Update(0.1);
        Assert.Equal(1, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0); // once_node 完成回 idle_loop，HP 仍 < 50 但不再触发
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // Edge 触发：护盾从 5 -> 0
        enemy.Health.Shield = 0;
        enemy.Update(0.1);
        Assert.Equal(2, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0); // 回 idle_loop，护盾仍为 0，不再重复触发
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // 护盾恢复再归零 -> 第二次上升沿触发
        enemy.Health.Shield = 5;
        enemy.Update(0.1);
        enemy.Health.Shield = 0;
        enemy.Update(0.1);
        Assert.Equal(2, ((IValuedEntityAction)enemy.PendingAction!.Action).Value.Value);
        enemy.Update(1.0);

        // Cooldown 触发与冷却
        enemy.Health.Shield = 12;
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
    public void BuiltIn_Conditions_And_External_Cancel_Recovery_Work()
    {
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "conditions"),
            "idle",
            Nodes:
            [
                new("idle", 2.0, Idle, new FixedActionTransition("idle")),
                new("triggered", 1.0, Attack(4), new StopActionTransition()),
            ],
            Interrupts:
            [
                new(
                    new AllActionCondition(
                    [
                        new HpAboveCondition(Value: 5),
                        new BlockBelowCondition(Value: 2),
                        new AlliesCountCondition(Min: 1, Max: 1),
                        new EnemiesCountCondition(Min: 1, Max: 1),
                        new BattleTimeCondition(Min: 1.5),
                        new ActionCountCondition(Min: 1),
                        new DistanceToTargetCondition(Min: 2.0, Max: 4.0),
                        new AnyActionCondition([new NotActionCondition(new HasShieldCondition(Min: 1))]),
                    ]),
                    "triggered"),
            ]);

        var (_, _, enemy) = SetupBattle(graph, enemyHp: 20);
        enemy.Update(0.1); // 进入 idle，battleElapsed=0.1

        // 外部取消：不计入 ActionCount
        enemy.PendingAction = null;
        enemy.Update(0.1); // 恢复 idle，actionCount 仍为 0
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, enemy.PendingAction!.Action.TypeID);

        // 完成一次 idle，actionCount 变为 1，battleElapsed 达到 2.2 >= 1.5，所有条件满足 -> 立刻跳到 triggered
        enemy.Update(2.0);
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
