using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

[DispatchContainer]
public static class AppStateViewModels
{
    public static TypeDispatch<IAppState, IScreenViewModel> Dispatch { get; } =
        DispatchManager.Create<IAppState, IScreenViewModel>(dispatch =>
        {
            dispatch.Register<MainMenuAppState>(state => new MainMenuViewModel(state));
            dispatch.Register<GameStartSelectionAppState>(state => new GameStartSelectionViewModel(state));
            dispatch.Register<GamePlayAppState>(state => new GamePlayViewModel(state.GamePlay));
            dispatch.Register<GamePlaySettlementAppState>(state => new GamePlaySettlementViewModel(state));
        });
}
