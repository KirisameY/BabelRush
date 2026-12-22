using BabelRushR.Core.App.States;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class GamePlaySettlementViewModel(GamePlaySettlementAppState state) : ViewModelBase, IScreenViewModel
{
    public GamePlaySettlementAppState SourceState => state;

    public GamePlayOutcome Outcome => state.Result.Outcome;

    public bool IsVictory => Outcome is GamePlayOutcome.Victory;

    public RegKey StartInfoID => state.StartInfo.ID;

    public ulong Seed => state.Result.Seed;

    public double ElapsedTime => state.Result.ElapsedTime;

    public void Restart()
    {
        if (IsDisposed) return;
        state.Restart();
    }

    public void RestartSameSeed()
    {
        if (IsDisposed) return;
        state.RestartSameSeed();
    }

    public void ReturnToMenu()
    {
        if (IsDisposed) return;
        state.ReturnToMenu();
    }
}
