using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

public class GamePlaySettlementViewModelTests
{
    private static GameStartInfo CreateInfo(string key = "hero") =>
        new(RegKey.From("pack", key), RegKey.From("pack", "hero"), RegKey.From("core", "404"), []);

    [Fact]
    public void Exposes_Result_Fields_And_Victory_Flag()
    {
        var info = CreateInfo("knight");
        var victoryState = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Victory, 123UL, 45.5));
        using var victoryVm = new GamePlaySettlementViewModel(victoryState);

        Assert.Same(victoryState, victoryVm.SourceState);
        Assert.Equal(GamePlayOutcome.Victory, victoryVm.Outcome);
        Assert.True(victoryVm.IsVictory);
        Assert.Equal(info.ID, victoryVm.StartInfoID);
        Assert.Equal(123UL, victoryVm.Seed);
        Assert.Equal(45.5, victoryVm.ElapsedTime, 10);

        var defeatState = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Defeat, 999UL, 12.25));
        using var defeatVm = new GamePlaySettlementViewModel(defeatState);

        Assert.Equal(GamePlayOutcome.Defeat, defeatVm.Outcome);
        Assert.False(defeatVm.IsVictory);
    }

    [Fact]
    public void Commands_Forward_To_State_And_Stop_After_Dispose()
    {
        var info = CreateInfo();
        var seeds = new List<ulong>();
        var options = new GameFlowOptions(
            GamePlayFactory: (seed, _) =>
            {
                seeds.Add(seed);
                return CommonGamePlay.Create(seed, new TestEntity(maxHP: 10));
            },
            EntityTypeResolver: key => new RecordEntityType(key, 20),
            RandomSeedFactory: () => 555UL);

        var settlement1 = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Defeat, 42UL, 3.0), options);
        using var app = new CommonApp(settlement1);
        using var vm1 = new GamePlaySettlementViewModel(settlement1);

        vm1.Restart();
        Assert.IsType<GamePlayAppState>(app.CurrentState);
        Assert.Equal([555UL], seeds);

        var settlement2 = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Victory, 77UL, 8.0), options);
        app.TransitionTo(settlement2);
        using var vm2 = new GamePlaySettlementViewModel(settlement2);

        vm2.RestartSameSeed();
        Assert.IsType<GamePlayAppState>(app.CurrentState);
        Assert.Equal([555UL, 77UL], seeds);

        var settlement3 = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Defeat, 88UL, 1.0), options);
        app.TransitionTo(settlement3);
        var vm3 = new GamePlaySettlementViewModel(settlement3);
        vm3.Dispose();

        vm3.Restart();
        vm3.RestartSameSeed();
        vm3.ReturnToMenu();
        Assert.Same(settlement3, app.CurrentState);
        Assert.Equal([555UL, 77UL], seeds);

        using var vm3Active = new GamePlaySettlementViewModel(settlement3);
        vm3Active.ReturnToMenu();
        Assert.IsType<MainMenuAppState>(app.CurrentState);
    }
}
