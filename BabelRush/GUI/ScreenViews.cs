using BabelRushR.Game.GUI.Menu;
using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game.GUI;

/// <summary>
///     顶层互斥页面的 VM 到节点原型的分发表。
/// </summary>
[DispatchContainer]
public static class ScreenViews
{
    public static TypeDispatch<IScreenViewModel, Node> Dispatch { get; } =
        DispatchManager.Create<IScreenViewModel, Node>(dispatch =>
        {
            dispatch.Register<MainMenuViewModel>(viewModel =>
            {
                var ui = MainMenuUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
            dispatch.Register<GameStartSelectionViewModel>(viewModel =>
            {
                var ui = CharacterSelectUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
            dispatch.Register<GamePlayViewModel>(viewModel =>
            {
                var ui = GamePlayUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
            dispatch.Register<GamePlaySettlementViewModel>(viewModel =>
            {
                var ui = GamePlaySettlementUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
        });
}
