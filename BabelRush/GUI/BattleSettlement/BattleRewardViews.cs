using BabelRushR.Game.GUI.BattleSettlement.Entries;
using BabelRushR.Game.GUI.BattleSettlement.SubScreens;
using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game.GUI.BattleSettlement;

[DispatchContainer]
public static class BattleRewardViews
{
    public static TypeDispatch<BattleRewardViewModel, Control> EntryDispatch { get; } =
        DispatchManager.Create<BattleRewardViewModel, Control>(dispatch =>
        {
            dispatch.Register<CardChoiceRewardViewModel>(viewModel =>
            {
                var ui = CardChoiceRewardEntryUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
        });

    public static TypeDispatch<BattleRewardViewModel, Control> DetailDispatch { get; } =
        DispatchManager.Create<BattleRewardViewModel, Control>(dispatch =>
        {
            dispatch.Register<CardChoiceRewardViewModel>(viewModel =>
            {
                var ui = CardChoiceRewardUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
        });
}
