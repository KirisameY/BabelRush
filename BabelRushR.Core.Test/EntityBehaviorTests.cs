using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Data;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Behaviors;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Entity.Types;

using KirisameY.Registration.Data;

using Tomlyn;

using Zio;
using Zio.FileSystems;

namespace BabelRushR.Core.Test;

public class EntityBehaviorTests
{
    [Fact]
    public void PlaceHolder_Behavior_And_Type_Are_Singletons_And_Use_Core404()
    {
        var behavior = PlaceHolderEntityBehavior.Instance;
        var behaviorType = PlaceHolderEntityBehaviorType.Instance;

        Assert.Same(behavior, PlaceHolderEntityBehavior.Instance);
        Assert.Same(behaviorType, PlaceHolderEntityBehaviorType.Instance);
        Assert.Equal(RegKey.From("core", "404"), behaviorType.ID);
        Assert.Same(behavior, behaviorType.CreateBehavior());

        var entity = new TestEntity(maxHP: 10);
        behavior.Update(entity, 0.5);
        Assert.Equal(10, entity.Health.HP);
        Assert.Equal(0, entity.Position);
    }

    [Fact]
    public void EntityBehaviorType_Fallback_Is_Placeholder()
    {
        Assert.Same(PlaceHolderEntityBehaviorType.Instance, EntityBehaviorType.Fallback);
    }

    [Fact]
    public void DelegateEntityBehavior_Forwards_Update_Arguments()
    {
        var calls = new List<(IEntity Entity, double Delta)>();
        var behaviorType = new DelegateEntityBehaviorType(
            RegKey.From("test", "move"),
            (entity, delta) =>
            {
                calls.Add((entity, delta));
                entity.Position += delta * 2;
            });

        Assert.Equal(RegKey.From("test", "move"), behaviorType.ID);

        var entity = new TestEntity(maxHP: 10);
        var behavior = behaviorType.CreateBehavior();
        behavior.Update(entity, 0.25);

        var call = Assert.Single(calls);
        Assert.Same(entity, call.Entity);
        Assert.Equal(0.25, call.Delta, 6);
        Assert.Equal(0.5, entity.Position, 6);
    }

    [Fact]
    public void DelegateEntityBehaviorType_FromFactory_Creates_Independent_Behavior_Instances()
    {
        var behaviorType = DelegateEntityBehaviorType.FromFactory(
            RegKey.From("test", "counter"),
            () =>
            {
                var elapsed = 0.0;
                return (entity, delta) =>
                {
                    elapsed += delta;
                    entity.Position = elapsed;
                };
            });

        var entityA = new TestEntity(maxHP: 10);
        var entityB = new TestEntity(maxHP: 10);
        var behaviorA = behaviorType.CreateBehavior();
        var behaviorB = behaviorType.CreateBehavior();

        Assert.NotSame(behaviorA, behaviorB);

        behaviorA.Update(entityA, 1.5);
        behaviorA.Update(entityA, 0.5);
        behaviorB.Update(entityB, 0.25);

        Assert.Equal(2.0, entityA.Position, 6);
        Assert.Equal(0.25, entityB.Position, 6);
    }

    [Fact]
    public void RecordEntityType_Supports_Empty_Single_Multiple_And_Collection_Behaviors()
    {
        var b1 = new DelegateEntityBehaviorType(RegKey.From("test", "b1"), (_, _) => { });
        var b2 = new DelegateEntityBehaviorType(RegKey.From("test", "b2"), (_, _) => { });

        var emptyType = new RecordEntityType(RegKey.From("test", "empty"), 10);
        var singleType = new RecordEntityType(RegKey.From("test", "single"), 10, b1);
        var multiType = new RecordEntityType(RegKey.From("test", "multi"), 10, b1, b2);
        var spreadType = new RecordEntityType(RegKey.From("test", "spread"), 10, [b1, b2]);

        Assert.Empty(emptyType.Behaviors);
        Assert.Single(singleType.Behaviors, b1);
        Assert.Equal([b1, b2], multiType.Behaviors);
        Assert.Equal([b1, b2], spreadType.Behaviors);

        var emptyEntity = Assert.IsType<RecordTypedEntity>(emptyType.CreateEntity());
        emptyEntity.Update(0.1);
        Assert.Empty(emptyEntity.Behaviors);
    }

    [Fact]
    public void RecordTypedEntity_Executes_Behaviors_In_Order_And_Isolates_Instance_State()
    {
        var order = new List<string>();
        var first = new DelegateEntityBehaviorType(
            RegKey.From("test", "first"),
            (entity, delta) =>
            {
                order.Add($"first:{delta}");
                entity.Position += 1;
            });
        var second = DelegateEntityBehaviorType.FromFactory(
            RegKey.From("test", "second"),
            () =>
            {
                var count = 0;
                return (entity, _) =>
                {
                    count++;
                    order.Add($"second:{count}");
                    entity.Position += count * 10;
                };
            });

        var entityType = new RecordEntityType(RegKey.From("test", "runner"), 15, first, second);
        var entity1 = Assert.IsType<RecordTypedEntity>(entityType.CreateEntity());
        var entity2 = Assert.IsType<RecordTypedEntity>(entityType.CreateEntity());

        Assert.Same(entityType, entity1.Type);
        Assert.Equal(entityType.ID, entity1.DisplayKey);
        Assert.Equal(2, entity1.Behaviors.Count);

        entity1.Update(0.5);
        entity1.Update(0.5);
        entity2.Update(0.25);

        Assert.Equal(["first:0.5", "second:1", "first:0.5", "second:2", "first:0.25", "second:1"], order);
        Assert.Equal(1 + 10 + 1 + 20, entity1.Position, 6);
        Assert.Equal(1 + 10, entity2.Position, 6);
    }

    [Fact]
    public void RecordTypedEntity_Does_Not_Update_Behaviors_When_Dead()
    {
        var calls = 0;
        var entityType = new RecordEntityType(
            RegKey.From("test", "dead_guard"),
            10,
            new DelegateEntityBehaviorType(RegKey.From("test", "hit"), (_, _) => calls++));

        var entity = Assert.IsType<RecordTypedEntity>(entityType.CreateEntity());
        entity.Health.HP = 0;

        entity.Update(0.5);

        Assert.Equal(0, calls);
    }

    [Fact]
    public void RecordTypedEntity_Stops_Remaining_Behaviors_When_Earlier_Behavior_Kills_Entity()
    {
        var secondCalled = false;
        var killSelf = new DelegateEntityBehaviorType(
            RegKey.From("test", "kill_self"),
            (entity, _) => entity.Health.HP = 0);
        var second = new DelegateEntityBehaviorType(
            RegKey.From("test", "after"),
            (_, _) => secondCalled = true);

        var entityType = new RecordEntityType(RegKey.From("test", "lethal"), 10, killSelf, second);
        var entity = Assert.IsType<RecordTypedEntity>(entityType.CreateEntity());

        entity.Update(0.5);

        Assert.False(entity.IsAlive);
        Assert.False(secondCalled);
    }
}

[Collection("Contents")]
public class EntityBehaviorSerializationTests
{
    public EntityBehaviorSerializationTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void DelayedRecordEntityType_Deserializes_Omitted_Single_And_Array_Behaviors()
    {
        const string toml = """
                            [[entity]]
                            id = "dummy"
                            max_hp = 10

                            [[entity]]
                            id = "walker"
                            max_hp = 20
                            behaviors = "patrol"

                            [[entity]]
                            id = "boss"
                            max_hp = 100
                            behaviors = ["patrol", "other:slam"]
                            """;

        var options = SerializingOptions.WithDefaultNamespace("pack") with
        {
            RootValueHandling = TomlRootValueHandling.WrapInRootKey,
            RootValueKeyName = "entity",
        };
        var entities = TomlSerializer.Deserialize<IReadOnlyList<IEntityType>>(toml, options)!;

        Assert.Equal(3, entities.Count);

        var dummy = Assert.IsType<DelayedRecordEntityType>(entities[0]);
        Assert.Equal(RegKey.From("pack", "dummy"), dummy.ID);
        Assert.Equal(10, dummy.MaxHP);
        Assert.Empty(dummy.Behaviors);

        var walker = Assert.IsType<DelayedRecordEntityType>(entities[1]);
        Assert.Equal(RegKey.From("pack", "walker"), walker.ID);
        Assert.Equal([RegKey.From("pack", "patrol")], walker.Behaviors);

        var boss = Assert.IsType<DelayedRecordEntityType>(entities[2]);
        Assert.Equal(RegKey.From("pack", "boss"), boss.ID);
        Assert.Equal([RegKey.From("pack", "patrol"), RegKey.From("other", "slam")], boss.Behaviors);
    }

    [Fact]
    public void DelayedRecordEntityType_Resolves_Missing_Behavior_To_Placeholder()
    {
        var delayed = new DelayedRecordEntityType(RegKey.From("pack", "missing_beh_entity"), 12)
        {
            Behaviors = [RegKey.From("pack", "non_existent_behavior")]
        };

        using var _ = RegistryTestAccessor.FreezeTemporarily(EntityBehaviorType.Registry);
        var entity = Assert.IsType<RecordTypedEntity>(delayed.CreateEntity());
        var behavior = Assert.Single(entity.Behaviors);
        Assert.Same(PlaceHolderEntityBehavior.Instance, behavior);

        entity.Update(0.5);
        Assert.Equal(12, entity.Health.HP);
    }

    [Fact]
    public void ListedTomlDataRegistrant_Loads_Polymorphic_EntityBehaviorTypes_From_Behaviors_Directory()
    {
        using var fs = new MemoryFileSystem();
        fs.CreateDirectory("/behaviors");
        fs.WriteAllText(
            "/behaviors/move.toml",
            """
            [[behavior]]
            "$type" = "test_advance"
            id = "advance"
            speed = 4.5

            [[behavior]]
            "$type" = "pack:test_advance"
            id = "other:dash"
            speed = 12.0
            """);

        var target = new RecordingRegisterTarget<IEntityBehaviorType>();
        var registrant = new ListedTomlDataRegistrant<IEntityBehaviorType>("/behaviors", "behavior", b => b.ID);
        registrant.AcceptTarget(target);

        registrant.Load("pack", fs);

        Assert.Equal(2, target.Items.Count);
        var advance = Assert.IsType<TestAdvanceBehaviorType>(target.Items[RegKey.From("pack", "advance")]);
        Assert.Equal(4.5, advance.Speed, 6);

        var dash = Assert.IsType<TestAdvanceBehaviorType>(target.Items[RegKey.From("other", "dash")]);
        Assert.Equal(12.0, dash.Speed, 6);

        var entity = new RecordEntityType(RegKey.From("pack", "mover"), 10, advance).CreateEntity();
        entity.Update(2.0);
        Assert.Equal(9.0, entity.Position, 6);
    }

    [Fact]
    public void LoadPacks_Wires_Toml_Behaviors_Into_Entities_End_To_End()
    {
        using var env = new PackTestEnvironment();
        using var _isolateBehaviors = RegistryTestAccessor.IsolateEntries(EntityBehaviorType.Registry);
        using var _isolateEntities = RegistryTestAccessor.IsolateEntries(EntityType.Registry);
        env.AddDirectoryPack(
            new PackSpec("behavior-pack-e2e")
               .WithFile(
                    "data/behaviors/behaviors.toml",
                    """
                    [[behavior]]
                    "$type" = "pack:test_advance"
                    id = "march"
                    speed = 3.0
                    """)
               .WithFile(
                    "data/entities/entities.toml",
                    """
                    [[entity]]
                    id = "marcher"
                    max_hp = 18
                    behaviors = "march"
                    """));

        env.Load();

        using var _freezeBehaviors = RegistryTestAccessor.FreezeTemporarily(EntityBehaviorType.Registry);
        using var _freezeEntities = RegistryTestAccessor.FreezeTemporarily(EntityType.Registry);

        var behaviorType = Assert.IsType<TestAdvanceBehaviorType>(
            EntityBehaviorType.Registry[RegKey.From("behavior-pack-e2e", "march")]);
        Assert.Equal(3.0, behaviorType.Speed, 6);

        var entityType = Assert.IsType<DelayedRecordEntityType>(
            EntityType.Registry[RegKey.From("behavior-pack-e2e", "marcher")]);
        var entity = Assert.IsType<RecordTypedEntity>(entityType.CreateEntity());
        Assert.Equal(18, entity.Health.MaxHP.Value);

        entity.Update(2.5);
        Assert.Equal(7.5, entity.Position, 6);
    }
}

[TomlDerivedType<IEntityBehaviorType>("pack", "test_advance")]
public sealed record TestAdvanceBehaviorType(RegKey ID, double Speed) : IEntityBehaviorType
{
    public IEntityBehavior CreateBehavior() => new DelegateEntityBehavior((entity, delta) => entity.Position += Speed * delta);
}
