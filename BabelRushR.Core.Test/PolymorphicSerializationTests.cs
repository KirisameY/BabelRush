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
            action = { type = "core:id", id = "core:idle" }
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
    public void Default_Derived_Type_Can_Coexist_With_Explicit_Key_And_Round_Trip()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var omitted = Assert.IsType<DualDerived>(TomlSerializer.Deserialize<IDualBase>("""
            value = 10
            """, options));
        Assert.Equal(10, omitted.Value);

        var byShortKey = Assert.IsType<DualDerived>(TomlSerializer.Deserialize<IDualBase>("""
            "$type" = "dual"
            value = 20
            """, options));
        Assert.Equal(20, byShortKey.Value);

        var byFullKey = Assert.IsType<DualDerived>(TomlSerializer.Deserialize<IDualBase>("""
            "$type" = "pack:dual"
            value = 30
            """, options));
        Assert.Equal(30, byFullKey.Value);

        IDualBase instance = new DualDerived(42);
        var toml = TomlSerializer.Serialize(instance, options);
        var roundTripped = Assert.IsType<DualDerived>(TomlSerializer.Deserialize<IDualBase>(toml, options));
        Assert.Equal(42, roundTripped.Value);
    }

    [Fact]
    public void Concrete_Polymorphic_Base_Can_Register_Itself_As_Default_And_Keyed_Derived_Type()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");

        var byDefault = TomlSerializer.Deserialize<ConcretePolyBase>("""
            name = "default"
            """, options);
        Assert.Equal(typeof(ConcretePolyBase), byDefault!.GetType());
        Assert.Equal("default", byDefault.Name);

        var byBaseKey = TomlSerializer.Deserialize<ConcretePolyBase>("""
            "$type" = "base"
            name = "explicit_base"
            """, options);
        Assert.Equal(typeof(ConcretePolyBase), byBaseKey!.GetType());
        Assert.Equal("explicit_base", byBaseKey.Name);

        var bySubKey = Assert.IsType<ConcretePolySub>(TomlSerializer.Deserialize<ConcretePolyBase>("""
            "$type" = "sub"
            name = "child"
            extra = 7
            """, options));
        Assert.Equal("child", bySubKey.Name);
        Assert.Equal(7, bySubKey.Extra);

        var baseRoundTrip = TomlSerializer.Deserialize<ConcretePolyBase>(
            TomlSerializer.Serialize(new ConcretePolyBase("rt_base"), options), options);
        Assert.Equal(typeof(ConcretePolyBase), baseRoundTrip!.GetType());
        Assert.Equal("rt_base", baseRoundTrip.Name);

        ConcretePolyBase subInstance = new ConcretePolySub("rt_sub", 9);
        var subRoundTrip = Assert.IsType<ConcretePolySub>(
            TomlSerializer.Deserialize<ConcretePolyBase>(TomlSerializer.Serialize(subInstance, options), options));
        Assert.Equal("rt_sub", subRoundTrip.Name);
        Assert.Equal(9, subRoundTrip.Extra);
    }

    [Fact]
    public void Concrete_Polymorphic_Base_With_Default_Only_Round_Trips_Without_Discriminator()
    {
        var options = SerializingOptions.WithDefaultNamespace("pack");
        var instance = new ConcreteDefaultOnlyBase(99);

        var toml = TomlSerializer.Serialize(instance, options);
        Assert.DoesNotContain("$type", toml);

        var roundTripped = TomlSerializer.Deserialize<ConcreteDefaultOnlyBase>(toml, options);
        Assert.Equal(typeof(ConcreteDefaultOnlyBase), roundTripped!.GetType());
        Assert.Equal(99, roundTripped.Code);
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

    [Theory]
    [InlineData(InvalidPolymorphicCase.AbstractDefault, "must not be abstract")]
    [InlineData(InvalidPolymorphicCase.UnassignableDefault, "not assignable")]
    public void CollectOptions_Rejects_Invalid_Default_Derived_Type(InvalidPolymorphicCase kind, string expectedMessage)
    {
        var ex = LoadBadPolymorphicAssembly(kind);
        Assert.Contains(expectedMessage, ex.Message);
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
        var defaultDerivedProp = typeof(TomlPolymorphicTypeAttribute).GetProperty(nameof(TomlPolymorphicTypeAttribute.DefaultDerivedType))!;
        var derivedKeyedCtor = typeof(TomlDerivedTypeAttribute).GetConstructor([typeof(Type), typeof(string), typeof(string)])!;

        var baseAttributes = TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract;
        var baseTypeBuilder = module.DefineType($"{assemblyName}.ITestBase", baseAttributes);
        Type? baseType = null;

        if (kind is InvalidPolymorphicCase.AbstractDefault)
        {
            var abstractImpl = module.DefineType(
                $"{assemblyName}.AbstractImpl", TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Abstract);
            abstractImpl.AddInterfaceImplementation(baseTypeBuilder);
            var createdAbstract = abstractImpl.CreateType();
            baseTypeBuilder.SetCustomAttribute(new CustomAttributeBuilder(
                polyBaseAttrCtor, [], [defaultDerivedProp], [createdAbstract]));
            baseType = baseTypeBuilder.CreateType();
        }
        else if (kind is InvalidPolymorphicCase.UnassignableDefault)
        {
            var unrelated = module.DefineType($"{assemblyName}.Unrelated", TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed);
            unrelated.DefineDefaultConstructor(MethodAttributes.Public);
            var createdUnrelated = unrelated.CreateType();
            baseTypeBuilder.SetCustomAttribute(new CustomAttributeBuilder(
                polyBaseAttrCtor, [], [defaultDerivedProp], [createdUnrelated]));
            baseType = baseTypeBuilder.CreateType();
        }
        else
        {
            if (kind is not InvalidPolymorphicCase.UnmarkedBase)
                baseTypeBuilder.SetCustomAttribute(new CustomAttributeBuilder(polyBaseAttrCtor, []));
            baseType = baseTypeBuilder.CreateType();
        }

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

    [TomlPolymorphicType<DualDerived>]
    private interface IDualBase
    {
        int Value { get; }
    }

    [TomlDerivedType<IDualBase>("pack", "dual")]
    private sealed record DualDerived(int Value) : IDualBase;

    [TomlPolymorphicType<ConcretePolyBase>]
    [TomlDerivedType<ConcretePolyBase>("pack", "base")]
    private record ConcretePolyBase(string Name);

    [TomlDerivedType<ConcretePolyBase>("pack", "sub")]
    private sealed record ConcretePolySub(string Name, int Extra) : ConcretePolyBase(Name);

    [TomlPolymorphicType<ConcreteDefaultOnlyBase>]
    private record ConcreteDefaultOnlyBase(int Code);

    public enum InvalidPolymorphicCase
    {
        UnmarkedBase,
        DuplicateRegKey,
        DuplicateDerivedType,
        AbstractDefault,
        UnassignableDefault,
        InvalidSegments,
    }
}
