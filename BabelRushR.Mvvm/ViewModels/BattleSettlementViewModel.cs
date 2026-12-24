using BabelRushR.Core.Battle;
using BabelRushR.Core.Loot;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;
using KirisameY.NotifiableCollections.EventArgs;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class BattleSettlementViewModel : ViewModelBase, IGamePlayOverlayViewModel
{
    #region Construction & Lifetime

    private readonly BattleSettlement _settlement;

    public BattleSettlementViewModel(BattleSettlement settlement)
    {
        _settlement = settlement;
        Rewards     = CollectionWrapper.List(settlement.PendingRewards, WrapReward, Track);
        Rewards.ListUpdated += OnRewardsUpdated;
        Track(new ActionDisposable(() => Rewards.ListUpdated -= OnRewardsUpdated));
    }

    protected override void DisposeCore() => _activeReward = null;

    #endregion


    #region Rewards & Selection

    public BattleSettlement SourceSettlement => _settlement;

    public IReadOnlyNotifiableList<BattleRewardViewModel> Rewards { get; }

    private BattleRewardViewModel? _activeReward;
    public BattleRewardViewModel? ActiveReward
    {
        get => _activeReward;
        private set
        {
            if (ReferenceEquals(_activeReward, value)) return;
            _activeReward = value;
            OnPropertyChanged();
        }
    }

    public void OpenReward(BattleRewardViewModel reward)
    {
        if (IsDisposed || !Rewards.Contains(reward)) return;
        ActiveReward = reward;
    }

    public void CloseActiveReward()
    {
        if (IsDisposed) return;
        ActiveReward = null;
    }

    public void SkipAll()
    {
        if (IsDisposed) return;
        _settlement.Complete();
    }

    private BattleRewardViewModel WrapReward(IReward reward)
    {
        var vm = BattleRewardViewModels.Create(reward, _settlement);
        vm.OpenRequested  += () => OpenReward(vm);
        vm.CloseRequested += () => CloseReward(vm);
        return vm;
    }

    private void CloseReward(BattleRewardViewModel reward)
    {
        if (!IsDisposed && ReferenceEquals(_activeReward, reward))
            ActiveReward = null;
    }

    private void OnRewardsUpdated(object? _, ListUpdateEventArgs<BattleRewardViewModel> args)
    {
        if (IsDisposed || _activeReward is not { } active) return;

        switch (args)
        {
            case IListItemReplacedEventArgs<BattleRewardViewModel> replaced:
            {
                var oldItems = replaced.OldItems.ToList();
                var oldIndex = oldItems.FindIndex(item => ReferenceEquals(item, active));
                if (oldIndex >= 0)
                    ActiveReward = replaced.NewItems.ElementAt(oldIndex);
                break;
            }
            // Cleared 派生自 Removed，必须先判。
            case IListItemClearedEventArgs<BattleRewardViewModel>:
                ActiveReward = null;
                break;
            case IListItemRemovedEventArgs<BattleRewardViewModel> removed:
                if (removed.RemovedItems.Any(item => ReferenceEquals(item, active)))
                    ActiveReward = null;
                break;
            case IListResetEventArgs<BattleRewardViewModel>:
                if (!Rewards.Contains(active))
                    ActiveReward = null;
                break;
        }
    }

    #endregion
}
