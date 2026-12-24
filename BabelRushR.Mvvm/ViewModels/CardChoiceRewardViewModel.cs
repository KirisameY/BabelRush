using BabelRushR.Core.Battle;
using BabelRushR.Core.Card;
using BabelRushR.Core.Loot;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Mvvm.ViewModels;

public sealed class CardChoiceOptionViewModel(ICard card, Action<ICard> choose) : ViewModelBase
{
    public ICard SourceCard => card;

    public CardViewModel Card => field ??= Track(new CardViewModel(card));

    public void Choose()
    {
        if (IsDisposed) return;
        choose(card);
    }
}

public sealed class CardChoiceRewardViewModel : BattleRewardViewModel
{
    #region Construction & Lifetime

    public CardChoiceRewardViewModel(CardChoiceReward reward, BattleSettlement settlement) : base(reward)
    {
        _reward = reward;
        foreach (var card in reward.Choices)
            _choices.Add(Track(new CardChoiceOptionViewModel(card, c => settlement.TryClaimCardChoice(_reward, c))));
    }

    protected override void DisposeCore() => _choices.Clear();

    #endregion


    #region Choices

    private readonly CardChoiceReward _reward;
    public CardChoiceReward SourceCardChoice => _reward;

    public int PickCount => _reward.PickCount;

    public int ChoiceCount => _reward.Choices.Length;

    private readonly NotifiableList<CardChoiceOptionViewModel> _choices = [];
    public IReadOnlyNotifiableList<CardChoiceOptionViewModel> Choices => field ??= _choices.AsReadOnlyNotifiableList();

    #endregion
}
