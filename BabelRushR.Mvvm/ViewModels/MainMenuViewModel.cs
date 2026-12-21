using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class MainMenuViewModel(Action? onStartGame = null, Action? onQuit = null)
    : ViewModelBase, IScreenViewModel
{
    public void StartGame()
    {
        if (IsDisposed) return;
        onStartGame?.Invoke();
    }

    public void Quit()
    {
        if (IsDisposed) return;
        onQuit?.Invoke();
    }
}
