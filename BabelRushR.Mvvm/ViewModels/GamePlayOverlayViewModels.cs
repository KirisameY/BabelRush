using BabelRushR.Core.Battle;
using BabelRushR.Core.GamePlay.Overlays;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

[DispatchContainer]
public static class GamePlayOverlayViewModels
{
    public static TypeDispatch<IGamePlayOverlay, IGamePlayOverlayViewModel> Dispatch { get; } =
        DispatchManager.Create<IGamePlayOverlay, IGamePlayOverlayViewModel>(dispatch =>
        {
            dispatch.Register<BattleSettlement>(settlement => new BattleSettlementViewModel(settlement));
        });
}
