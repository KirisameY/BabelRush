using System.Reflection;
using System.Reflection.Emit;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Data;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Level;
using BabelRushR.Core.Loot;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

using Tomlyn;

using Zio;
using Zio.FileSystems;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public class PolymorphicSerializationTests
{
    public PolymorphicSerializationTests() => SerializingOptionsTestAccessor.ResetAndInitialize();

    [Fact]
    public void Same_Package_Short_Name_And_Full_Name_Both_Deserialize()
    {
        var coreOptions = SerializingOptions.WithDefaultNamespace("core");

        var byShort = TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "enemy_group"
            trigger_offset = 1.5
            """, coreOptions);
        var byFull = TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "core:enemy_group"
            trigger_offset = 2.5
            """, coreOptions);

        Assert.Equal(1.5, Assert.IsType<EnemyGroupExpression>(byShort).TriggerOffset, 6);
        Assert.Equal(2.5, Assert.IsType<EnemyGroupExpression>(byFull).TriggerOffset, 6);
    }

    [Fact]
    public void Cross_Package_Bare_Name_Fails_Without_Falling_Back_To_Core()
    {
        var otherOptions = SerializingOptions.WithDefaultNamespace("other");

        Assert.Throws<TomlException>(() => TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "enemy_group"
            """, otherOptions));

        var explicitCore = TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "core:enemy_group"
            """, otherOptions);
        Assert.IsType<EnemyGroupExpression>(explicitCore);
    }

    [Fact]
    public void Default_Options_Without_Namespace_Reject_Bare_Name_And_Accept_Full_Name()
    {
        Assert.Throws<TomlException>(() => TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "enemy_group"
            """, SerializingOptions.Default));

        var explicitCore = TomlSerializer.Deserialize<ISceneObjectExpression>("""
            type = "core:enemy_group"
            """, SerializingOptions.Default);
        Assert.IsType<EnemyGroupExpression>(explicitCore);
    }

    [Theory]
    [InlineData("")]
    [InlineData(":foo")]
    [InlineData("core:")]
    [InlineData("a:b:c")]
    public void Invalid_Discriminator_RegKey_Throws_With_Original_Line_Number(string badKey)
    {
        var toml = $"""
                    offset = 1.0
                    [object]
                    trigger_offset = 2.0
                    type = "{badKey}"
                    trigger_range_offset = 3.0
                    """;

        var options = SerializingOptions.WithDefaultNamespace("core");
        var ex = Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<RoomObjectWrapper>(toml, options));

        Assert.Equal(4, ex.Line);
    }

    [Fact]
    public void Discriminator_In_Middle_Of_Table_Ignores_Nested_Same_Named_Keys_And_Keeps_Line_Number()
    {
        const string toml = """
                            id = "room_nested"
                            length = 30.0

                            [[contents]]
                            offset = 5.0
                            [contents.object]
                            trigger_offset = 1.0
                            loot_table = { "$type" = "core:id", tables = "drop_a" }
                            enemies = [
                                { offset = 2.0, entity = { type = "core:id", id = "slime" } }
                            ]
                            type = "core:enemy_group"
                            trigger_range_offset = -2.0
                            """;

        var room = Assert.IsType<RecordRoomDefinition>(
            TomlSerializer.Deserialize<IRoomDefinition>(toml, SerializingOptions.WithDefaultNamespace("pack")));

        var group = Assert.IsType<EnemyGroupExpression>(Assert.Single(room.Contents).Object);
        Assert.Equal(1.0, group.TriggerOffset, 6);
        Assert.Equal(-2.0, group.TriggerRangeOffset, 6);
        Assert.Equal([RegKey.From("pack", "drop_a")], Assert.IsType<DelayedRecordLootTableExpression>(group.LootTable).Tables);
        var enemy = Assert.Single(group.Enemies);
        Assert.Equal(RegKey.From("pack", "slime"), Assert.IsType<DelayedRecordTypedEntityExpression>(enemy.Entity).Id);

        const string badToml = """
                               id = "room_bad"
                               length = 30.0

                               [[contents]]
                               offset = 5.0
                               [contents.object]
                               trigger_offset = 1.0
                               enemies = [
                                   { offset = 2.0, entity = { type = "core:id", id = "slime" } }
                               ]
                               type = "core:missing"
                               trigger_range_offset = -2.0
                               """;

        var ex = Assert.Throws<TomlException>(() =>
            TomlSerializer.Deserialize<IRoomDefinition>(badToml, SerializingOptions.WithDefaultNamespace("pack")));
        Assert.Equal(11, ex.Line);
    }

    [Fact]
    public void Inline_Table_Table_Array_And_Listed_Registrant_Preserve_Default_Namespace()
    {
        using var fs = new MemoryFileSystem();
        fs.CreateDirectory("/behaviors");
        fs.WriteAllText(
            "/behaviors/ai.toml",
            """
            [[behavior]]
            "$type" = "core:action_graph"
            id = "local_ai"
            entry = "start"

            [[behavior.nodes]]
            id = "start"
            duration = 1.0
            action = { type = "core:idle" }
            next = { "$type" = "test_external_fixed", target = "start" }
            """);

        var target = new RecordingRegisterTarget<IEntityBehaviorType>();
        var registrant = new ListedTomlDataRegistrant<IEntityBehaviorType>("/behaviors", "behavior", b => b.ID);
        registrant.AcceptTarget(target);
        registrant.Load("pack", fs);

        var behavior = Assert.IsType<ActionGraphBehaviorType>(target.Items[RegKey.From("pack", "local_ai")]);
        Assert.IsType<ExternalFixedTransition>(Assert.Single(behavior.Nodes).Next);
    }

    [Fact]
    public void Write_Formats_Discriminator_Relative_To_Options_Namespace_And_Round_Trips()
    {
        ISceneObjectExpression expr = new EnemyGroupExpression(
            [new(new DelayedRecordTypedEntityExpression(RegKey.From("pack", "slime")), 3.0)],
            new DelayedRecordLootTableExpression { Tables = [RegKey.From("pack", "drop_a")] },
            TriggerOffset: 2.0,
            TriggerRangeOffset: -1.0);

        var coreOptions = SerializingOptions.WithDefaultNamespace("core");
        var coreToml = TomlSerializer.Serialize(expr, coreOptions);
        Assert.Contains("type = \"enemy_group\"", coreToml);
        Assert.DoesNotContain("type = \"core:enemy_group\"", coreToml);
        var coreRoundTrip = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<ISceneObjectExpression>(coreToml, coreOptions));
        Assert.Equal(2.0, coreRoundTrip.TriggerOffset, 6);
        Assert.Equal(-1.0, coreRoundTrip.TriggerRangeOffset, 6);
        Assert.Equal(RegKey.From("pack", "slime"), Assert.IsType<DelayedRecordTypedEntityExpression>(Assert.Single(coreRoundTrip.Enemies).Entity).Id);

        var otherOptions = SerializingOptions.WithDefaultNamespace("other");
        var otherToml = TomlSerializer.Serialize(expr, otherOptions);
        Assert.Contains("type = \"core:enemy_group\"", otherToml);
        var otherRoundTrip = Assert.IsType<EnemyGroupExpression>(TomlSerializer.Deserialize<ISceneObjectExpression>(otherToml, otherOptions));
        Assert.Equal(2.0, otherRoundTrip.TriggerOffset, 6);
        Assert.Equal(RegKey.From("pack", "slime"), Assert.IsType<DelayedRecordTypedEntityExpression>(Assert.Single(otherRoundTrip.Enemies).Entity).Id);
    }

    [Fact]
    public void Default_Derived_Type_Round_Trips_Without_Discriminator()
    {
        ICardType card = new DelayedRecordCardType(RegKey.From("pack", "slash"), 1);
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var toml = TomlSerializer.Serialize(card, options);
        Assert.DoesNotContain("$type", toml);

        var parsed = Assert.IsType<DelayedRecordCardType>(TomlSerializer.Deserialize<ICardType>(toml, options));
        Assert.Equal(RegKey.From("pack", "slash"), parsed.ID);
        Assert.Equal(1, parsed.Cost);
    }

    [Fact]
    public void CollectOptions_Rejects_Derived_Type_With_Unmarked_Base()
    {
        var ex = LoadBadPolymorphicAssembly(InvalidPolymorphicCase.UnmarkedBase);
        Assert.Contains(nameof(TomlPolymorphicTypeAttribute), ex.Message);
    }

    [Fact]
    public void CollectOptions_Rejects_Duplicate_Discriminator_RegKey()
    {
        var ex = LoadBadPolymorphicAssembly(InvalidPolymorphicCase.DuplicateRegKey);
        Assert.Contains("dup:same", ex.Message);
    }

    [Fact]
    public void CollectOptions_Rejects_Same_Derived_Type_Registered_With_Multiple_Discriminators()
    {
        var ex = LoadBadPolymorphicAssembly(InvalidPolymorphicCase.DuplicateDerivedType);
        Assert.Contains("more than once", ex.Message);
    }

    [Fact]
    public void CollectOptions_Rejects_Multiple_Default_Derived_Types()
    {
        var ex = LoadBadPolymorphicAssembly(InvalidPolymorphicCase.DuplicateDefault);
        Assert.Contains("Multiple default", ex.Message);
    }

    [Theory]
    [InlineData("", "key")]
    [InlineData("ns", "")]
    [InlineData("a:b", "key")]
    [InlineData("ns", "a:b")]
    public void CollectOptions_Rejects_Invalid_Discriminator_RegKey_Segments(string ns, string key)
    {
        var ex = LoadBadPolymorphicAssembly(InvalidPolymorphicCase.InvalidSegments, ns, key);
        Assert.Contains("invalid discriminator RegKey", ex.Message);
    }

    private static InvalidOperationException LoadBadPolymorphicAssembly(
        InvalidPolymorphicCase kind, string ns = "bad", string key = "key")
    {
        using var env = new PackTestEnvironment();
        var assemblyName = $"BadPoly_{kind}_{Guid.NewGuid():N}";
        env.AddDirectoryPack(
            new PackSpec("bad-poly-pack")
               .WithFile("$assemblies/bad.dll", BuildInvalidPolymorphicAssembly(assemblyName, kind, ns, key)));

        return Assert.Throws<InvalidOperationException>(() => env.Load());
    }

    private static byte[] BuildInvalidPolymorphicAssembly(
        string assemblyName, InvalidPolymorphicCase kind, string ns, string key)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);

        var polyBaseAttrCtor = typeof(TomlPolymorphicTypeAttribute).GetConstructor(Type.EmptyTypes)!;
        var derivedDefaultCtor = typeof(TomlDerivedTypeAttribute).GetConstructor([typeof(Type)])!;
        var derivedKeyedCtor = typeof(TomlDerivedTypeAttribute).GetConstructor([typeof(Type), typeof(string), typeof(string)])!;

        var baseAttributes = TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract;
        var baseTypeBuilder = module.DefineType($"{assemblyName}.ITestBase", baseAttributes);
        if (kind is not InvalidPolymorphicCase.UnmarkedBase)
            baseTypeBuilder.SetCustomAttribute(new CustomAttributeBuilder(polyBaseAttrCtor, []));
        var baseType = baseTypeBuilder.CreateType();

        TypeBuilder DefineImpl(string name)
        {
            var tb = module.DefineType($"{assemblyName}.{name}", TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed);
            tb.AddInterfaceImplementation(baseType);
            tb.DefineDefaultConstructor(MethodAttributes.Public);
            return tb;
        }

        switch (kind)
        {
            case InvalidPolymorphicCase.UnmarkedBase:
            {
                var impl = DefineImpl("Impl");
                impl.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, "bad", "one"]));
                impl.CreateType();
                break;
            }
            case InvalidPolymorphicCase.DuplicateRegKey:
            {
                var implA = DefineImpl("ImplA");
                implA.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, "dup", "same"]));
                implA.CreateType();

                var implB = DefineImpl("ImplB");
                implB.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, "dup", "same"]));
                implB.CreateType();
                break;
            }
            case InvalidPolymorphicCase.DuplicateDerivedType:
            {
                var impl = DefineImpl("Impl");
                impl.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, "bad", "one"]));
                impl.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, "bad", "two"]));
                impl.CreateType();
                break;
            }
            case InvalidPolymorphicCase.DuplicateDefault:
            {
                var implA = DefineImpl("ImplA");
                implA.SetCustomAttribute(new CustomAttributeBuilder(derivedDefaultCtor, [baseType]));
                implA.CreateType();

                var implB = DefineImpl("ImplB");
                implB.SetCustomAttribute(new CustomAttributeBuilder(derivedDefaultCtor, [baseType]));
                implB.CreateType();
                break;
            }
            case InvalidPolymorphicCase.InvalidSegments:
            {
                var impl = DefineImpl("Impl");
                impl.SetCustomAttribute(new CustomAttributeBuilder(derivedKeyedCtor, [baseType, ns, key]));
                impl.CreateType();
                break;
            }
        }

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    private sealed record RoomObjectWrapper(double Offset, ISceneObjectExpression Object);

    private enum InvalidPolymorphicCase
    {
        UnmarkedBase,
        DuplicateRegKey,
        DuplicateDerivedType,
        DuplicateDefault,
        InvalidSegments,
    }
}
