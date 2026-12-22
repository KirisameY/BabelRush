using BabelRushR.Core.App.States;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class MainMenuViewModel(MainMenuAppState state) : ViewModelBase, IScreenViewModel
{
    public void StartGame()
    {
        if (IsDisposed) return;
        state.OpenCharacterSelect();
    }

    public void Quit()
    {
        if (IsDisposed) return;
        state.Quit();
    }
}
