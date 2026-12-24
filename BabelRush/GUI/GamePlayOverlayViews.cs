using BabelRushR.Game.GUI.BattleSettlement;
using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game.GUI;

[DispatchContainer]
public static class GamePlayOverlayViews
{
    public static TypeDispatch<IGamePlayOverlayViewModel, Control> Dispatch { get; } =
        DispatchManager.Create<IGamePlayOverlayViewModel, Control>(dispatch =>
        {
            dispatch.Register<BattleSettlementViewModel>(viewModel =>
            {
                var ui = BattleSettlementOverlayUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
        });
}
