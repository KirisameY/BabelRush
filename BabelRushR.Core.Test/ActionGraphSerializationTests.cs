using BabelRushR.Core.Battle;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class ActionGraphSerializationTests
{
    public ActionGraphSerializationTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void ActionGraphBehaviorType_Deserializes_Shorthand_Transitions_Conditions_And_Rules()
    {
        const string toml = """
                            [[behavior]]
                            "$type" = "core:action_graph"
                            id = "goblin_ai"
                            entry = "slash"

                            [[behavior.interrupts]]
                            target = "enrage"
                            trigger_mode = "once"
                            [behavior.interrupts.when]
                            "$type" = "core:hp_below"
                            ratio = 0.5

                            [[behavior.nodes]]
                            id = "slash"
                            duration = 2.5
                            action = { type = "core:id", id = "core:attack", value = 6 }

                            [behavior.nodes.next]
                            "$type" = "core:weighted_random"
                            max_consecutive = 2
                            [[behavior.nodes.next.choices]]
                            target = "slash"
                            weight = 2
                            [[behavior.nodes.next.choices]]
                            target = "combo"
                            weight = 1

                            [[behavior.nodes.interrupts]]
                            target = "enrage"
                            trigger_mode = "edge"
                            [behavior.nodes.interrupts.when]
                            "$type" = "core:hp_below"
                            ratio = 0.3

                            [[behavior.nodes.interrupts]]
                            target = "rest"
                            after_global = true
                            trigger_mode = "cooldown"
                            cooldown = 4.0
                            [behavior.nodes.interrupts.when]
                            "$type" = "core:all"
                            [[behavior.nodes.interrupts.when.conditions]]
                            "$type" = "core:hp_below"
                            value = 80
                            [[behavior.nodes.interrupts.when.conditions]]
                            "$type" = "core:not"
                            [behavior.nodes.interrupts.when.conditions.condition]
                            "$type" = "core:hp_below"
                            value = 20

                            [[behavior.nodes]]
                            id = "combo"
                            duration = 1.5
                            action = { type = "core:id", id = "core:attack", value = 4 }
                            next = "rest"
                            interruptible = false

                            [[behavior.nodes]]
                            id = "rest"
                            duration = 1.0
                            action = { type = "core:id", id = "core:idle" }
                            [behavior.nodes.next]
                            "$type" = "core:stop"

                            [[behavior.nodes]]
                            id = "enrage"
                            duration = 2.0
                            interruptible = false
                            action = { type = "core:id", id = "core:attack", value = 10 }

                            [behavior.nodes.next]
                            "$type" = "core:conditional"
                            fallback = "rest"
                            [[behavior.nodes.next.branches]]
                            target = "slash"
                            [behavior.nodes.next.branches.when]
                            "$type" = "core:any"
                            [[behavior.nodes.next.branches.when.conditions]]
                            "$type" = "core:hp_below"
                            ratio = 0.25
                            [[behavior.nodes.next.branches.when.conditions]]
                            "$type" = "core:hp_below"
                            value = 10
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack") with
        {
            RootValueHandling = TomlRootValueHandling.WrapInRootKey,
            RootValueKeyName = "behavior",
        };
        var behaviors = TomlSerializer.Deserialize<IReadOnlyList<IEntityBehaviorType>>(toml, options)!;
        var graph = Assert.IsType<ActionGraphBehaviorType>(Assert.Single(behaviors));

        Assert.Equal(RegKey.From("pack", "goblin_ai"), graph.ID);
        Assert.Equal("slash", graph.Entry);
        Assert.Equal(4, graph.Nodes.Count);

        var globalRule = Assert.Single(graph.Interrupts);
        Assert.Equal("enrage", globalRule.Target);
        Assert.Equal(InterruptTriggerMode.Once, globalRule.TriggerMode);
        Assert.IsType<HpBelowCondition>(globalRule.When);

        var slash = graph.Nodes[0];
        var weighted = Assert.IsType<WeightedRandomActionTransition>(slash.Next);
        Assert.Equal(2, weighted.MaxConsecutive);
        Assert.Equal(2, weighted.Choices.Count);
        Assert.Equal(2, slash.Interrupts.Count);
        Assert.False(slash.Interrupts[0].AfterGlobal);
        Assert.Equal(InterruptTriggerMode.Edge, slash.Interrupts[0].TriggerMode);
        Assert.True(slash.Interrupts[1].AfterGlobal);
        Assert.Equal(InterruptTriggerMode.Cooldown, slash.Interrupts[1].TriggerMode);
        Assert.Equal(4.0, slash.Interrupts[1].Cooldown, 6);
        Assert.IsType<AllActionCondition>(slash.Interrupts[1].When);

        var combo = graph.Nodes[1];
        Assert.False(combo.Interruptible);
        var shorthandFixed = Assert.IsType<FixedActionTransition>(combo.Next);
        Assert.Equal("rest", shorthandFixed.Target);

        var rest = graph.Nodes[2];
        var restAction = Assert.IsType<DelayedRecordTypedEntityActionExpression>(rest.Action);
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, restAction.Id);
        Assert.Equal(0, restAction.Value);
        Assert.IsType<StopActionTransition>(rest.Next);

        var enrage = graph.Nodes[3];
        Assert.False(enrage.Interruptible);
        var conditional = Assert.IsType<ConditionalActionTransition>(enrage.Next);
        Assert.Equal("rest", conditional.Fallback);
        Assert.IsType<AnyActionCondition>(Assert.Single(conditional.Branches).When);
    }

    [Fact]
    public void External_DerivedType_Coexists_With_Core_DerivedType_And_Resolves_Default_Namespace()
    {
        const string toml = """
                            [[behavior]]
                            "$type" = "core:action_graph"
                            id = "ext_ai"
                            entry = "a"

                            [[behavior.interrupts]]
                            target = "b"
                            trigger_mode = "once"
                            [behavior.interrupts.when]
                            "$type" = "test_external_always"

                            [[behavior.nodes]]
                            id = "a"
                            duration = 1.0
                            action = { type = "core:id", id = "core:idle" }
                            [behavior.nodes.next]
                            "$type" = "pack:test_external_fixed"
                            target = "b"

                            [[behavior.nodes]]
                            id = "b"
                            duration = 1.0
                            action = { type = "core:id", id = "core:attack", value = 2 }
                            [behavior.nodes.next]
                            "$type" = "core:stop"
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack") with
        {
            RootValueHandling = TomlRootValueHandling.WrapInRootKey,
            RootValueKeyName = "behavior",
        };
        var behaviors = TomlSerializer.Deserialize<IReadOnlyList<IEntityBehaviorType>>(toml, options)!;
        var graph = Assert.IsType<ActionGraphBehaviorType>(Assert.Single(behaviors));

        Assert.IsType<ExternalAlwaysCondition>(Assert.Single(graph.Interrupts).When);
        Assert.IsType<ExternalFixedTransition>(graph.Nodes[0].Next);
        Assert.IsType<StopActionTransition>(graph.Nodes[1].Next);
    }

    [Fact]
    public void LoadPacks_Runs_ActionGraph_Entity_End_To_End()
    {
        using var env = new PackTestEnvironment();
        using var _isolateBehaviors = RegistryTestAccessor.IsolateEntries(EntityBehaviorType.Registry);
        using var _isolateEntities = RegistryTestAccessor.IsolateEntries(EntityType.Registry);

        env.AddDirectoryPack(
            new PackSpec("ag-pack-e2e")
               .WithFile(
                    "data/behaviors/ai.toml",
                    """
                    [[behavior]]
                    "$type" = "core:action_graph"
                    id = "slime_ai"
                    entry = "poke"

                    [[behavior.interrupts]]
                    target = "rage"
                    trigger_mode = "once"
                    [behavior.interrupts.when]
                    "$type" = "core:hp_below"
                    ratio = 0.5

                    [[behavior.nodes]]
                    id = "poke"
                    duration = 2.0
                    action = { type = "core:id", id = "core:attack", value = 5 }
                    next = "wait"

                    [[behavior.nodes]]
                    id = "wait"
                    duration = 1.0
                    action = { type = "core:id", id = "core:idle" }
                    next = "poke"

                    [[behavior.nodes]]
                    id = "rage"
                    duration = 1.0
                    interruptible = false
                    action = { type = "core:id", id = "core:attack", value = 12 }
                    next = "wait"
                    """)
               .WithFile(
                    "data/entities/enemies.toml",
                    """
                    [[entity]]
                    id = "slime"
                    max_hp = 20
                    behaviors = "slime_ai"
                    """));

        env.Load();

        using var _freezeBehaviors = RegistryTestAccessor.FreezeTemporarily(EntityBehaviorType.Registry);
        using var _freezeEntities = RegistryTestAccessor.FreezeTemporarily(EntityType.Registry);
        using var _freezeActions = RegistryTestAccessor.FreezeTemporarily(EntityActionType.Registry);

        var entityType = EntityType.Registry[RegKey.From("ag-pack-e2e", "slime")];
        var slime = entityType.CreateEntity();
        var player = new TestEntity(maxHP: 40);
        var gamePlay = TestGamePlay.Assemble();

        gamePlay.Scene.AddObject(player);
        gamePlay.Scene.AddObject(slime);
        gamePlay.Battle.TryJoinBattle(player, BattleSide.Ally);
        gamePlay.Battle.TryJoinBattle(slime, BattleSide.Enemy);

        slime.Update(0.1); // 进入 poke(5)
        Assert.Equal(5, ((IValuedEntityAction)slime.PendingAction!.Action).Value.Value);

        slime.Update(2.0); // 执行 poke(5)，切到 wait
        Assert.Equal(35, player.Health.HP);
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, slime.PendingAction!.Action.TypeID);

        slime.Health.HP = 8; // < 50%
        slime.Update(0.1);   // 立刻打断切到 rage(12)
        Assert.Equal(12, ((IValuedEntityAction)slime.PendingAction!.Action).Value.Value);

        slime.Update(1.0);   // 执行 rage(12)
        Assert.Equal(23, player.Health.HP);
    }

    [Fact]
    public void Transition_Table_Error_Preserves_Original_Toml_Line_Number()
    {
        const string toml = """
                            [[behavior]]
                            "$type" = "core:action_graph"
                            id = "bad_transition_line"
                            entry = "first"

                            [[behavior.nodes]]
                            id = "first"
                            duration = 1.0
                            action = { type = "core:id", id = "core:idle" }
                            next = "second"

                            [[behavior.nodes]]
                            id = "second"
                            duration = 1.0
                            action = { type = "core:id", id = "core:idle" }
                            [behavior.nodes.next]
                            "$type" = "does_not_exist"
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack") with
        {
            RootValueHandling = TomlRootValueHandling.WrapInRootKey,
            RootValueKeyName = "behavior",
        };

        var ex = Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<IReadOnlyList<IEntityBehaviorType>>(toml, options));

        // 未知 "$type" 位于原始 TOML 第 17 行，而不是子表内的第 1 行。
        Assert.Equal(17, ex.Line);
    }

    [Fact]
    public void TomlTypeInfoHelper_Caches_Resolved_TypeInfo_Per_Options()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var first = TomlTypeInfoHelper.ResolveTypeInfo(options, typeof(IActionTransition));
        var second = TomlTypeInfoHelper.ResolveTypeInfo(options, typeof(IActionTransition));
        var fallbackFirst = TomlTypeInfoHelper.ResolveFallbackTypeInfo(options, typeof(IActionTransition));
        var fallbackSecond = TomlTypeInfoHelper.ResolveFallbackTypeInfo(options, typeof(IActionTransition));

        Assert.Same(first, second);
        Assert.Same(fallbackFirst, fallbackSecond);
        Assert.NotSame(first, fallbackFirst);
    }
}

[TomlDerivedType<IActionCondition>("pack", "test_external_always")]
public sealed record ExternalAlwaysCondition : IActionCondition
{
    public bool Evaluate(ActionGraphContext ctx) => true;
}

[TomlDerivedType<IActionTransition>("pack", "test_external_fixed")]
public sealed record ExternalFixedTransition(string Target) : IActionTransition
{
    public string? SelectNext(ActionGraphContext ctx) => Target;

    public IEnumerable<string> ReferencedNodeIds => [Target];
}
