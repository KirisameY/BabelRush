using System.Reflection;

using BabelRushR.Core.Card.Pools;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common;
using BabelRushR.Core.Data;
using BabelRushR.Core.Entity.Behaviors.Types;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.EntityAction.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Level;
using BabelRushR.Core.Loot;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public sealed class CodeDataRegistrationTests : IDisposable
{
    public CodeDataRegistrationTests() => CodeRegistrationTestHook.Clear();

    public void Dispose() => CodeRegistrationTestHook.Clear();

    [Fact]
    public void LoadPacks_Runs_Code_Registrars_For_A_Pure_Code_Pack_Without_Data_Directory()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _actions = RegistryTestAccessor.IsolateEntries(EntityActionType.Registry);
        using var _levels = RegistryTestAccessor.IsolateEntries(LevelDefinition.Registry);

        var addedCardId = RegKey.From("codeonly", "added_card");
        var overwrittenCardId = RegKey.From("codeonly", "overwritten_card");
        var registrantCardId = RegKey.From("codeonly", "registrant_card");
        var actionId = RegKey.From("codeonly", "ping");
        var levelId = RegKey.From("codeonly", "custom_level");

        var addedCard = new RecordCardType(addedCardId, 1, []);
        var firstCard = new RecordCardType(overwrittenCardId, 1, []);
        var secondCard = new RecordCardType(overwrittenCardId, 3, []);
        var registrantCard = new RecordCardType(registrantCardId, 2, []);
        var action = new DelegateEntityActionType(actionId, static (_, _) => { });
        var level = new TestLevelDefinition(levelId, static _ => throw new NotSupportedException());

        CodeRegistrationTestHook.Register("pure_code", ctx =>
        {
            Assert.True(ctx.Add(CardType.Registry, addedCardId, addedCard));
            ctx.AddOrOverwrite(CardType.Registry, overwrittenCardId, firstCard);
            ctx.AddOrOverwrite(CardType.Registry, overwrittenCardId, secondCard);
            ctx.Register(CardType.Registry, new DelegateRegistrant<ICardType>(t => t.AddItem(registrantCardId, registrantCard)));
            Assert.True(ctx.Target(EntityActionType.Registry).AddItem(actionId, action));
            ctx.Add(LevelDefinition.Registry, levelId, level);
        });

        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(new PackSpec("codeonly")
                           .WithFile("$assemblies/CodeOnly.dll",
                                     TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.Pure", "pure_code")));

        env.Load();

        Assert.Same(addedCard, CardType.Registry[addedCardId]);
        Assert.Same(secondCard, CardType.Registry[overwrittenCardId]);
        Assert.Same(registrantCard, CardType.Registry[registrantCardId]);
        Assert.Same(action, EntityActionType.Registry[actionId]);
        Assert.Same(level, LevelDefinition.Registry[levelId]);
    }

    [Fact]
    public void LoadPacks_Runs_Code_Registrars_In_Load_Order_So_Later_Pack_Overrides_Earlier_Pack()
    {
        using var _actions = RegistryTestAccessor.IsolateEntries(EntityActionType.Registry);

        var sharedId = RegKey.From("shared", "strike_ex");
        var earlyAction = new DelegateEntityActionType(sharedId, static (_, _) => { });
        var lateAction = new DelegateEntityActionType(sharedId, static (_, _) => { });
        List<string> callOrder = [];

        CodeRegistrationTestHook.Register("order_early", ctx =>
        {
            callOrder.Add("early");
            ctx.AddOrOverwrite(EntityActionType.Registry, sharedId, earlyAction);
        });
        CodeRegistrationTestHook.Register("order_late", ctx =>
        {
            callOrder.Add("late");
            ctx.AddOrOverwrite(EntityActionType.Registry, sharedId, lateAction);
        });

        using var env = new PackTestEnvironment();
        // 先加入 late，靠 load_after 确保 early 先执行。
        env.AddDirectoryPack(new PackSpec("late")
                           .After("early")
                           .WithFile("$assemblies/Late.dll",
                                     TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.Late", "order_late")));
        env.AddDirectoryPack(new PackSpec("early")
                           .WithFile("$assemblies/Early.dll",
                                     TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.Early", "order_early")));

        env.Load();

        Assert.Equal(["early", "late"], callOrder);
        Assert.Same(lateAction, EntityActionType.Registry[sharedId]);
    }

    [Fact]
    public void LoadPacks_Allows_Toml_Data_To_Override_Code_Registered_Defaults()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);

        var cardId = RegKey.From("mixed", "bolt");
        var codeCard = new RecordCardType(cardId, 9, []);

        CodeRegistrationTestHook.Register("mixed_code", ctx =>
        {
            ctx.AddOrOverwrite(CardType.Registry, cardId, codeCard);
        });

        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(new PackSpec("mixed")
                           .WithFile("$assemblies/Mixed.dll",
                                     TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.Mixed", "mixed_code"))
                           .WithFile("data/cards/bolt.toml", """
                                                             [[card]]
                                                             id = "bolt"
                                                             cost = 2
                                                             """));

        env.Load();

        var resolved = CardType.Registry[cardId];
        Assert.NotSame(codeCard, resolved);
        Assert.Equal(2, resolved.CreateCard().Cost.Value);
    }

    [Fact]
    public void All_BuiltIn_Core_Registries_Support_Code_Registration()
    {
        using var _cards = RegistryTestAccessor.IsolateEntries(CardType.Registry);
        using var _pools = RegistryTestAccessor.IsolateEntries(CardPool.Registry);
        using var _loots = RegistryTestAccessor.IsolateEntries(LootTable.Registry);
        using var _starts = RegistryTestAccessor.IsolateEntries(GameStartInfos.Registry);
        using var _entities = RegistryTestAccessor.IsolateEntries(EntityType.Registry);
        using var _behaviors = RegistryTestAccessor.IsolateEntries(EntityBehaviorType.Registry);
        using var _actions = RegistryTestAccessor.IsolateEntries(EntityActionType.Registry);
        using var _rooms = RegistryTestAccessor.IsolateEntries(RoomDefinition.Registry);
        using var _levels = RegistryTestAccessor.IsolateEntries(LevelDefinition.Registry);

        var key = RegKey.From("allreg", "sample");
        CodeRegistrationTestHook.Register("all_builtin", ctx =>
        {
            ctx.AddOrOverwrite(CardType.Registry, key, new RecordCardType(key, 1, []));
            ctx.AddOrOverwrite(CardPool.Registry, key, new ExplicitCardPool(key, []));
            ctx.AddOrOverwrite(LootTable.Registry, key, new CompositeLootTable(key));
            ctx.AddOrOverwrite(GameStartInfos.Registry, key, new GameStartInfo(key, key, key));
            ctx.AddOrOverwrite(EntityType.Registry, key, new RecordEntityType(key, 10));
            ctx.AddOrOverwrite(EntityBehaviorType.Registry, key, new DelegateEntityBehaviorType(key, static (_, _) => { }));
            ctx.AddOrOverwrite(EntityActionType.Registry, key, new DelegateEntityActionType(key, static (_, _) => { }));
            ctx.AddOrOverwrite(RoomDefinition.Registry, key, new TestRoomDefinition(key, 100));
            ctx.AddOrOverwrite(LevelDefinition.Registry, key, new TestLevelDefinition(key, static _ => throw new NotSupportedException()));
        });

        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(new PackSpec("allreg")
                           .WithFile("$assemblies/AllReg.dll",
                                     TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.AllBuiltIn", "all_builtin")));

        env.Load();

        Assert.True(CardType.Registry.ContainsKey(key));
        Assert.True(CardPool.Registry.ContainsKey(key));
        Assert.True(LootTable.Registry.ContainsKey(key));
        Assert.True(GameStartInfos.Registry.ContainsKey(key));
        Assert.True(EntityType.Registry.ContainsKey(key));
        Assert.True(EntityBehaviorType.Registry.ContainsKey(key));
        Assert.True(EntityActionType.Registry.ContainsKey(key));
        Assert.True(RoomDefinition.Registry.ContainsKey(key));
        Assert.True(LevelDefinition.Registry.ContainsKey(key));
    }

    [Fact]
    public void Custom_Registry_Built_With_Code_Registration_Accepts_Items_And_Freezes_On_Done()
    {
        var doneSource = new ManualRegisterDoneSource();
        var customRegistry = new RegistryBuilder<string>()
                            .WithFallback(static _ => "fallback")
                            .WithRegisterDoneEventSource(doneSource)
                            .BuildWithCodeRegistration();

        var key = RegKey.From("custom", "item");
        IRegisterTarget<string>? capturedTarget = null;
        CodeRegistrationTestHook.Register("custom_reg", ctx =>
        {
            capturedTarget = ctx.Target(customRegistry);
            Assert.True(capturedTarget.IsAvailableToRegister);
            ctx.Add(customRegistry, key, "value");
        });

        var asm = LoadTempAssembly(
            "Fixture.CodeReg.CustomReg",
            TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.CustomReg", "custom_reg"));

        DataRegistrationManager.RunCodeRegistrars([asm]);
        doneSource.Raise();

        Assert.Equal("value", customRegistry[key]);
        Assert.NotNull(capturedTarget);
        Assert.False(capturedTarget.IsAvailableToRegister);
        Assert.Throws<InvalidOperationException>(() => capturedTarget.AddItem(RegKey.From("custom", "late"), "x"));
    }

    [Fact]
    public void Plain_Registry_Without_Code_Registration_Throws_When_Targeted()
    {
        var plainRegistry = new RegistryBuilder<string>()
                           .WithFallback(static _ => "fallback")
                           .WithRegisterDoneEventSource(new ManualRegisterDoneSource())
                           .Build();

        var context = new CodeRegistrationContext();
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => context.Target(plainRegistry));
            Assert.Contains("does not support code registration", ex.Message);
        }
        finally
        {
            context.Deactivate();
        }
    }

    [Fact]
    public void Cached_Context_And_Target_Fail_After_RunCodeRegistrars_Completes()
    {
        var customRegistry = new RegistryBuilder<string>()
                            .WithFallback(static _ => "fallback")
                            .WithRegisterDoneEventSource(new ManualRegisterDoneSource())
                            .BuildWithCodeRegistration();

        CodeRegistrationContext? capturedContext = null;
        IRegisterTarget<string>? capturedTarget = null;
        CodeRegistrationTestHook.Register("scope_escape", ctx =>
        {
            capturedContext = ctx;
            capturedTarget = ctx.Target(customRegistry);
        });

        var asm = LoadTempAssembly(
            "Fixture.CodeReg.ScopeEscape",
            TestAssemblyBuilder.BuildCodeDataRegistrarAssembly("Fixture.CodeReg.ScopeEscape", "scope_escape"));

        DataRegistrationManager.RunCodeRegistrars([asm]);

        Assert.NotNull(capturedContext);
        Assert.NotNull(capturedTarget);
        Assert.False(capturedTarget.IsAvailableToRegister);
        Assert.Throws<InvalidOperationException>(() => capturedContext.Target(customRegistry));
        Assert.Throws<InvalidOperationException>(() => capturedContext.Add(customRegistry, RegKey.From("a", "b"), "v"));
        Assert.Throws<InvalidOperationException>(() => capturedTarget.AddItem(RegKey.From("a", "b"), "v"));
        Assert.Throws<InvalidOperationException>(() => capturedTarget.AddOrOverwriteItem(RegKey.From("a", "b"), "v"));
    }

    [Theory]
    [InlineData(InvalidRegistrarKind.MissingInterface)]
    [InlineData(InvalidRegistrarKind.Abstract)]
    [InlineData(InvalidRegistrarKind.OpenGeneric)]
    public void RunCodeRegistrars_Rejects_Invalid_Registrar_Types(InvalidRegistrarKind kind)
    {
        var asmName = $"Fixture.CodeReg.Invalid.{kind}";
        var asm = LoadTempAssembly(asmName, TestAssemblyBuilder.BuildInvalidCodeDataRegistrarAssembly(asmName, kind));

        Assert.Throws<InvalidOperationException>(() => DataRegistrationManager.RunCodeRegistrars([asm]));
    }

    private static Assembly LoadTempAssembly(string name, byte[] bytes)
    {
        // 使用 PackAssemblyLoadContext 隔离临时测试程序集，确保后续 LoadPacks 按当轮顺序表跳过它们而不互相污染。
        var alc = new PackAssemblyLoadContext($"TempTestAsm({name})", []);
        using var stream = new MemoryStream(bytes);
        return alc.LoadFromStream(stream);
    }

    private sealed class DelegateRegistrant<T>(Action<IRegisterTarget<T>> action) : IRegistrant<T>
    {
        public void AcceptTarget(IRegisterTarget<T> target) => action(target);
    }

    private sealed class ManualRegisterDoneSource : IRegisterDoneEventSource
    {
        public event Action? RegisterDone;

        public void Raise() => RegisterDone?.Invoke();
    }
}
