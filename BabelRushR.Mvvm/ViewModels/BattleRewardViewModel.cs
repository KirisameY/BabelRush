using BabelRushR.Core.Loot;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

public abstract class BattleRewardViewModel(IReward reward) : ViewModelBase
{
    public IReward SourceReward => reward;

    public event Action? OpenRequested;

    public event Action? CloseRequested;

    public void Open()
    {
        if (IsDisposed) return;
        OpenRequested?.Invoke();
    }

    public void Skip()
    {
        if (IsDisposed) return;
        CloseRequested?.Invoke();
    }
}
