using BabelRushR.Core.Battle;
using BabelRushR.Core.Loot;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

[DispatchContainer]
public static class BattleRewardViewModels
{
    public static TypeDispatch<IReward, Func<BattleSettlement, BattleRewardViewModel>> Dispatch { get; } =
        DispatchManager.Create<IReward, Func<BattleSettlement, BattleRewardViewModel>>(dispatch =>
        {
            dispatch.Register<CardChoiceReward>(reward => settlement => new CardChoiceRewardViewModel(reward, settlement));
        });

    public static BattleRewardViewModel Create(IReward reward, BattleSettlement settlement) =>
        Dispatch.Create(reward)(settlement);
}
