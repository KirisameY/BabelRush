using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Actions;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

using Tomlyn;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class EntityActionExpressionTests
{
    public EntityActionExpressionTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void Deserializes_Default_Table_Explicit_Core_Id_And_Custom_Derived_Expression()
    {
        var coreOptions = SerializingOptions.WithDefaultNamespace("core");
        var packOptions = SerializingOptions.WithDefaultNamespace("pack");

        // var defaultWithValue = TomlSerializer.Deserialize<IEntityActionExpression>("""
        //     id = "core:attack"
        //     value = 7
        //     """, packOptions);
        // var defaultWithoutValue = TomlSerializer.Deserialize<IEntityActionExpression>("""
        //     id = "core:idle"
        //     """, packOptions);
        var explicitCoreId = TomlSerializer.Deserialize<IEntityActionExpression>("""
            "type" = "core:id"
            id = "core:attack"
            value = 4
            """, packOptions);
        var explicitShortId = TomlSerializer.Deserialize<IEntityActionExpression>("""
            "type" = "id"
            id = "attack"
            value = 5
            """, coreOptions);
        var custom = TomlSerializer.Deserialize<IEntityActionExpression>("""
            "type" = "test_custom_action"
            amount = 9
            """, packOptions);

        // Assert.Equal(new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 7), defaultWithValue);
        // Assert.Equal(new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Idle.ID), defaultWithoutValue);
        Assert.Equal(new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 4), explicitCoreId);
        Assert.Equal(new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 5), explicitShortId);
        Assert.Equal(new CustomTestActionExpression(9), custom);
    }

    [Fact]
    public void Invalid_Table_And_Unknown_Discriminator_Preserve_Original_Line_Number()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var stringToml = """
                         label = "a"
                         action = "core:idle"
                         """;
        Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<ActionWrapper>(stringToml, options));

        var unknownTypeToml = """
                              label = "a"
                              [action]
                              "$type" = "does_not_exist"
                              """;
        var unknownTypeEx = Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<ActionWrapper>(unknownTypeToml, options));
        Assert.Equal(3, unknownTypeEx.Line);
    }

    [Fact]
    public void Serialize_And_Deserialize_Round_Trip_For_Top_Level_And_DelayedRecordCardType()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");
        IEntityActionExpression expr = new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 8);

        var topToml = TomlSerializer.Serialize(expr, options);
        Assert.DoesNotContain("$type", topToml);
        var parsedTop = Assert.IsType<DelayedRecordTypedEntityActionExpression>(
            TomlSerializer.Deserialize<IEntityActionExpression>(topToml, options));
        Assert.Equal(expr, parsedTop);

        ICardType card = new DelayedRecordCardType(
            RegKey.From("pack", "combo"),
            2,
            [
                new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 6),
                new CustomTestActionExpression(3),
            ]);

        var cardToml = TomlSerializer.Serialize(card, options);
        var parsedCard = Assert.IsType<DelayedRecordCardType>(
            TomlSerializer.Deserialize<ICardType>(cardToml, options));
        Assert.Equal(2, parsedCard.Actions.Count);
        Assert.Equal(new DelayedRecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack.ID, 6), parsedCard.Actions[0]);
        Assert.Equal(new CustomTestActionExpression(3), parsedCard.Actions[1]);
    }

    [Fact]
    public void DelayedRecordCardType_With_Mixed_Expressions_Creates_All_Actions()
    {
        const string toml = """
                            id = "mixed"
                            cost = 1
                            actions = [
                                { type = "core:id", id = "core:idle" },
                                { "type" = "core:id", id = "core:attack", value = 6 },
                                { "type" = "test_custom_action", amount = 4 }
                            ]
                            """;

        var cardType = Assert.IsType<DelayedRecordCardType>(
            TomlSerializer.Deserialize<ICardType>(toml, SerializingOptions.WithDefaultNamespace("pack")));

        using var _freeze = RegistryTestAccessor.FreezeTemporarily(EntityActionType.Registry);
        var card = cardType.CreateCard();

        Assert.Equal(3, card.Actions.Count);
        Assert.Equal(ConstantEntityActionTypes.Idle.ID, card.Actions[0].TypeID);
        var attack = Assert.IsAssignableFrom<IValuedEntityAction>(card.Actions[1]);
        Assert.Equal(ConstantEntityActionTypes.Attack.ID, attack.TypeID);
        Assert.Equal(6, attack.Value.Value);
        var custom = Assert.IsAssignableFrom<IValuedEntityAction>(card.Actions[2]);
        Assert.Equal(CustomTestActionExpression.ActionTypeId, custom.TypeID);
        Assert.Equal(4, custom.Value.Value);
    }

    [Fact]
    public void Delayed_CreatePendingAction_Caches_Lookup_And_Custom_ActionGraph_Node_Executes()
    {
        using (RegistryTestAccessor.IsolateEntries(EntityActionType.Registry))
        {
            var customId = RegKey.From("pack", "cached_action");
            var firstType = new ValuedDelegateEntityActionType(customId, static (_, _, _) => { });
            var secondType = new DelegateEntityActionType(RegKey.From("pack", "replaced_action"), static (_, _) => { });
            RegistryTestAccessor.SetEntry(EntityActionType.Registry, customId, firstType);

            var delayed = new DelayedRecordTypedEntityActionExpression(customId, 5);
            using (RegistryTestAccessor.FreezeTemporarily(EntityActionType.Registry))
            {
                var pending = delayed.CreatePendingAction(2.0);
                var firstAction = Assert.IsAssignableFrom<IValuedEntityAction>(pending.Action);
                Assert.Equal(customId, firstAction.TypeID);
                Assert.Equal(5, firstAction.Value.Value);
                Assert.Equal(2.0, pending.Duration, 6);
            }

            // 替换注册表条目后再次创建，应仍复用首次懒初始化缓存的 ActionType。
            RegistryTestAccessor.SetEntry(EntityActionType.Registry, customId, secondType);
            using (RegistryTestAccessor.FreezeTemporarily(EntityActionType.Registry))
            {
                var cachedAction = Assert.IsAssignableFrom<IValuedEntityAction>(delayed.CreateAction());
                Assert.Equal(customId, cachedAction.TypeID);
                Assert.Equal(5, cachedAction.Value.Value);
            }
        }

        // 自定义 IEntityActionExpression 节点不依赖 EntityActionType.Registry，无需冻结注册表即可执行。
        var graph = new ActionGraphBehaviorType(
            RegKey.From("test", "custom_action_graph"),
            "heal",
            Nodes:
            [
                new("heal", 1.0, new CustomTestActionExpression(7), new StopActionTransition()),
            ]);

        var gamePlay = TestGamePlay.Assemble();
        var unit = Assert.IsType<RecordTypedEntity>(new RecordEntityType(RegKey.From("test", "unit"), 30, graph).CreateEntity());
        unit.Health.HP = 10;
        var dummy = new TestEntity(10);
        gamePlay.Scene.AddObject(unit);
        gamePlay.Scene.AddObject(dummy);
        gamePlay.Battle.TryJoinBattle(unit, BattleSide.Ally);
        gamePlay.Battle.TryJoinBattle(dummy, BattleSide.Enemy);

        unit.Update(0.1);
        Assert.Equal(CustomTestActionExpression.ActionTypeId, unit.PendingAction!.Action.TypeID);
        unit.Update(1.0);
        Assert.Equal(17, unit.Health.HP);
    }

    private sealed record ActionWrapper(IEntityActionExpression Action, string Label = "");
}

[TomlDerivedType<IEntityActionExpression>("pack", "test_custom_action")]
public sealed record CustomTestActionExpression(int Amount) : IEntityActionExpression
{
    public static readonly RegKey ActionTypeId = RegKey.From("pack", "test_custom_action");

    public IEntityAction CreateAction() =>
        new ValuedDelegateEntityAction(ActionTypeId, static (_, ctx, amount) => ctx.Actor.Health.HP += amount, Amount);
}
