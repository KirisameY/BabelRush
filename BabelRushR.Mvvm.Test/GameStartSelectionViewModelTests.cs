using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.NotifiableCollections.Collections;
using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

public class GameStartSelectionViewModelTests
{
    private static GameStartInfo CreateInfo(string ns, string key, string entityKey = "hero", params GameStartInfo.CardEntry[] deck) =>
        new(RegKey.From(ns, key), RegKey.From(ns, entityKey), RegKey.From("core", "404"), [.. deck]);

    [Fact]
    public void Empty_StartInfos_Leaves_Selection_Empty_And_Disables_Start()
    {
        using var vm = new GameStartSelectionViewModel([]);

        Assert.IsAssignableFrom<IReadOnlyNotifiableList<GameStartOptionViewModel>>(vm.Options);
        Assert.Empty(vm.Options);
        Assert.Null(vm.SelectedOption);
        Assert.False(vm.CanStart);
        Assert.False(vm.TryResolveStartRequest(out var startInfo, out var seed));
        Assert.Null(startInfo);
        Assert.Equal(0UL, seed);
    }

    [Fact]
    public void Options_Are_Sorted_By_ID_And_First_Is_Selected_By_Default()
    {
        var zeta = CreateInfo("pack", "zeta");
        var alpha = CreateInfo("pack", "alpha");
        var core = CreateInfo("core", "beta");

        using var vm = new GameStartSelectionViewModel(
            [zeta, alpha, core],
            entityTypeResolver: key => new RecordEntityType(key, 30));

        Assert.Equal(
            [core.ID, alpha.ID, zeta.ID],
            vm.Options.Select(o => o.DisplayKey));
        Assert.NotNull(vm.SelectedOption);
        Assert.Same(core, vm.SelectedOption.Source);
        Assert.True(vm.Options[0].IsSelected);
        Assert.False(vm.Options[1].IsSelected);
        Assert.False(vm.Options[2].IsSelected);
        Assert.True(vm.CanStart);
    }

    [Fact]
    public void Select_Updates_Selection_Notifies_And_Rejects_Foreign_Option()
    {
        var first = CreateInfo("pack", "a");
        var second = CreateInfo("pack", "b");
        var foreign = new GameStartOptionViewModel(CreateInfo("pack", "c"), key => new RecordEntityType(key, 10));

        using var vm = new GameStartSelectionViewModel([first, second], key => new RecordEntityType(key, 20));
        var recorded = NotificationRecorder.PropertyNames(vm);
        var firstOptEvents = NotificationRecorder.PropertyNames(vm.Options[0]);
        var secondOptEvents = NotificationRecorder.PropertyNames(vm.Options[1]);

        Assert.False(vm.Select(foreign));
        Assert.Same(first, vm.SelectedOption!.Source);
        Assert.Empty(recorded);

        vm.Options[1].Select();
        Assert.Same(second, vm.SelectedOption.Source);
        Assert.False(vm.Options[0].IsSelected);
        Assert.True(vm.Options[1].IsSelected);
        Assert.Contains(nameof(GameStartSelectionViewModel.SelectedOption), recorded);
        Assert.Contains(nameof(GameStartSelectionViewModel.CanStart), recorded);
        Assert.Contains(nameof(GameStartOptionViewModel.IsSelected), firstOptEvents);
        Assert.Contains(nameof(GameStartOptionViewModel.IsSelected), secondOptEvents);
    }

    [Fact]
    public void Option_Resolves_MaxHP_From_EntityType_Variants_And_Fallback()
    {
        var delayedKey = RegKey.From("pack", "delayed");
        var recordKey = RegKey.From("pack", "record");
        var customKey = RegKey.From("pack", "custom");

        IEntityType Resolve(RegKey key)
        {
            if (key == delayedKey) return new DelayedRecordEntityType(key, 42);
            if (key == recordKey) return new RecordEntityType(key, 28);
            return new CustomEntityType(key, 17);
        }

        var delayedOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s1"), delayedKey, RegKey.From("core", "404")), Resolve);
        var recordOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s2"), recordKey, RegKey.From("core", "404")), Resolve);
        var customOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s3"), customKey, RegKey.From("core", "404")), Resolve);
        var fallbackOpt = new GameStartOptionViewModel(GameStartInfos.Fallback);

        Assert.Equal(42, delayedOpt.MaxHP);
        Assert.Equal(28, recordOpt.MaxHP);
        Assert.Equal(17, customOpt.MaxHP);
        Assert.Equal(PlaceHolderEntityType.Instance.CreateEntity().Health.MaxHP.Value, fallbackOpt.MaxHP);
    }

    [Fact]
    public void Option_Aggregates_StartingDeck_Preserving_Order_And_Ignoring_NonPositive()
    {
        var strike = RegKey.From("pack", "strike");
        var defend = RegKey.From("pack", "defend");
        var invalid = RegKey.From("pack", "invalid");

        var info = CreateInfo(
            "pack", "hero", "hero",
            new(strike, 2),
            new(invalid, 0),
            new(defend, 1),
            new(invalid, -3),
            new(strike, 3));

        var option = new GameStartOptionViewModel(info, key => new RecordEntityType(key, 25));

        Assert.IsAssignableFrom<IReadOnlyNotifiableList<StartingDeckEntryViewModel>>(option.StartingDeck);
        Assert.Equal(
            [new StartingDeckEntryViewModel(strike, 5), new StartingDeckEntryViewModel(defend, 1)],
            option.StartingDeck);
        Assert.Equal(6, option.TotalCardCount);
    }

    [Fact]
    public void TryResolveStartRequest_Handles_Empty_Numeric_And_Text_Seeds()
    {
        var info = CreateInfo("pack", "hero");
        using var vm = new GameStartSelectionViewModel(
            [info],
            entityTypeResolver: key => new RecordEntityType(key, 20),
            randomSeedFactory: () => 987654321UL);

        vm.SetSeedText("   ");
        Assert.True(vm.TryResolveStartRequest(out var resolved, out var randomSeed));
        Assert.Same(info, resolved);
        Assert.Equal(987654321UL, randomSeed);

        vm.SetSeedText(" 42 ");
        Assert.True(vm.TryResolveStartRequest(out _, out var numericSeed));
        Assert.Equal(42UL, numericSeed);

        vm.SetSeedText("babel-seed");
        Assert.True(vm.TryResolveStartRequest(out _, out var textSeed1));
        Assert.True(vm.TryResolveStartRequest(out _, out var textSeed2));
        Assert.Equal(textSeed1, textSeed2);
        Assert.NotEqual(42UL, textSeed1);
    }

    [Fact]
    public void Back_And_Start_Forward_Callbacks_Guard_Empty_And_Stop_After_Dispose()
    {
        var backCount = 0;
        var started = new List<(ulong Seed, GameStartInfo Info)>();

        using var emptyVm = new GameStartSelectionViewModel(
            [],
            onBack: () => backCount++,
            onStart: (seed, info) => started.Add((seed, info)));
        emptyVm.Start();
        Assert.Empty(started);
        emptyVm.Back();
        Assert.Equal(1, backCount);

        var info = CreateInfo("pack", "hero");
        var vm = new GameStartSelectionViewModel(
            [info],
            entityTypeResolver: key => new RecordEntityType(key, 20),
            randomSeedFactory: () => 77UL,
            onBack: () => backCount++,
            onStart: (seed, startInfo) => started.Add((seed, startInfo)));

        vm.Start();
        Assert.Equal([(77UL, info)], started);

        vm.Dispose();
        vm.Back();
        vm.Start();
        Assert.Equal(1, backCount);
        Assert.Single(started);
    }

    private sealed class CustomEntityType(RegKey id, int maxHP) : IEntityType
    {
        public RegKey ID { get; } = id;

        public IEntity CreateEntity() => new TestEntity(maxHP);
    }
}
