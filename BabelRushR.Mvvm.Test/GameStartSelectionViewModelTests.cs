using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.NotifiableCollections.Collections;
using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

[Collection("Registry")]
public class GameStartSelectionViewModelTests
{
    private static GameStartInfo CreateInfo(string ns, string key, string entityKey = "hero", params GameStartInfo.CardEntry[] deck) =>
        new(RegKey.From(ns, key), RegKey.From(ns, entityKey), RegKey.From("core", "404"), [.. deck]);

    [Fact]
    public void Empty_StartInfos_Leaves_Selection_Empty_And_Disables_Start()
    {
        using var _ = RegistryTestAccessor.IsolateStartRegistries([], []);
        using var vm = new GameStartSelectionViewModel(new GameStartSelectionAppState());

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
        using var _ = RegistryTestAccessor.IsolateStartRegistries(
            [zeta, alpha, core],
            [new RecordEntityType(zeta.PlayerEntity, 30), new RecordEntityType(core.PlayerEntity, 30)]);

        using var vm = new GameStartSelectionViewModel(new GameStartSelectionAppState());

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
        var foreignInfo = CreateInfo("pack", "c");
        using var _ = RegistryTestAccessor.IsolateStartRegistries(
            [first, second],
            [new RecordEntityType(first.PlayerEntity, 20)]);

        var foreign = new GameStartOptionViewModel(foreignInfo);
        using var vm = new GameStartSelectionViewModel(new GameStartSelectionAppState());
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
        using var _ = RegistryTestAccessor.IsolateStartRegistries(
            [],
            [
                new DelayedRecordEntityType(delayedKey, 42),
                new RecordEntityType(recordKey, 28),
                new CustomEntityType(customKey, 17),
            ]);

        var delayedOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s1"), delayedKey, RegKey.From("core", "404")));
        var recordOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s2"), recordKey, RegKey.From("core", "404")));
        var customOpt = new GameStartOptionViewModel(new(RegKey.From("pack", "s3"), customKey, RegKey.From("core", "404")));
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
        using var _ = RegistryTestAccessor.IsolateStartRegistries(
            [info],
            [new RecordEntityType(info.PlayerEntity, 25)]);

        var option = new GameStartOptionViewModel(info);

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
        using var _scope = RegistryTestAccessor.IsolateStartRegistries(
            [info],
            [new RecordEntityType(info.PlayerEntity, 20)]);

        using var vm = new GameStartSelectionViewModel(new GameStartSelectionAppState());

        vm.SetSeedText("   ");
        Assert.True(vm.TryResolveStartRequest(out var resolved, out _));
        Assert.Same(info, resolved);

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
    public void Back_And_Start_Transition_App_Guard_Empty_And_Stop_After_Dispose()
    {
        using (RegistryTestAccessor.IsolateStartRegistries([], []))
        {
            var emptyState = new GameStartSelectionAppState();
            using var emptyApp = new CommonApp(emptyState);
            using var emptyVm = new GameStartSelectionViewModel(emptyState);
            emptyVm.Start();
            Assert.Same(emptyState, emptyApp.CurrentState);
            emptyVm.Back();
            Assert.IsType<MainMenuAppState>(emptyApp.CurrentState);
        }

        var info = CreateInfo("pack", "hero");
        using (RegistryTestAccessor.IsolateStartRegistries([info], [new RecordEntityType(info.PlayerEntity, 20)]))
        {
            var state = new GameStartSelectionAppState();
            using var app = new CommonApp(state);
            var vm = new GameStartSelectionViewModel(state);

            vm.Dispose();
            vm.Back();
            vm.Start();
            Assert.Same(state, app.CurrentState);

            using var activeVm = new GameStartSelectionViewModel(state);
            activeVm.SetSeedText("77");
            activeVm.Start();
            var play = Assert.IsType<GamePlayAppState>(app.CurrentState);
            Assert.Equal(77UL, play.GamePlay.Randoms.Seed);
            Assert.Same(info, play.StartInfo);
        }
    }

    private sealed class CustomEntityType(RegKey id, int maxHP) : IEntityType
    {
        public RegKey ID { get; } = id;

        public IEntity CreateEntity() => new TestEntity(maxHP);
    }
}
