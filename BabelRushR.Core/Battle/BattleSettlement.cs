using System.Collections.Immutable;
using System.Runtime.CompilerServices;

using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Battle;

public sealed class BattleSettlement : ObservableObject
{
    private readonly IGamePlay _gamePlay;
    private readonly NotifiableList<IReward> _pendingRewards = [];

    public BattleSettlement(IGamePlay gamePlay)
    {
        _gamePlay = gamePlay;
        gamePlay.EventBus.Subscribe<BattleEndedEvent>(OnBattleEnded);
    }

    public IReadOnlyNotifiableList<IReward> PendingRewards => field ??= _pendingRewards.AsReadOnlyNotifiableList();

    public bool IsActive => _pendingRewards.Count > 0;

    public bool TryClaimCardChoice(CardChoiceReward reward, ICardType chosenCard, CardPile targetPile = CardPile.Draw)
    {
        var index = _pendingRewards.IndexOf(reward);
        if (index < 0 || !reward.Choices.Contains(chosenCard)) return false;

        _gamePlay.PlayerState.CardDeck.AddCard(chosenCard.CreateCard(), targetPile);

        if (reward.PickCount <= 1 || reward.Choices.Length <= 1)
        {
            RemoveRewardAt(index);
        }
        else
        {
            var remaining = reward.Choices.Remove(chosenCard);
            _pendingRewards[index] = new CardChoiceReward(remaining, Math.Min(reward.PickCount - 1, remaining.Length));
        }

        return true;
    }

    public bool TrySkipReward(IReward reward)
    {
        var index = _pendingRewards.IndexOf(reward);
        if (index < 0) return false;

        RemoveRewardAt(index);
        return true;
    }

    public void Complete()
    {
        if (_pendingRewards.Count == 0) return;

        _pendingRewards.Clear();
        OnPropertyChanged(nameof(IsActive));
        _gamePlay.EventBus.Publish(new BattleSettlementCompletedEvent());
    }

    private void RemoveRewardAt(int index)
    {
        _pendingRewards.RemoveAt(index);
        if (_pendingRewards.Count == 0)
        {
            OnPropertyChanged(nameof(IsActive));
            _gamePlay.EventBus.Publish(new BattleSettlementCompletedEvent());
        }
    }

    private void OnBattleEnded(BattleEndedEvent e)
    {
        if (e.Reason is not BattleEndReason.Victory || e.LootTables.IsDefaultOrEmpty) return;

        _gamePlay.Defer(() => OpenSettlement(e.LootTables));
    }

    private void OpenSettlement(ImmutableArray<ILootTable> lootTables)
    {
        if (_gamePlay.Disposed || !_gamePlay.PlayerState.PCEntity.IsAlive) return;

        List<IReward> generated = [];
        foreach (var table in lootTables)
        {
            foreach (var reward in table.GenerateRewards(_gamePlay))
                generated.Add(reward);
        }

        if (generated.Count == 0) return;

        var wasActive = IsActive;
        foreach (var reward in generated)
            _pendingRewards.Add(reward);
        if (!wasActive) OnPropertyChanged(nameof(IsActive));

        _gamePlay.EventBus.Publish(new BattleSettlementStartedEvent([.. generated]));
    }

    [GamePlayAttachedLogic]
    private sealed class Initializer : IGamePlayAttachedLogic
    {
        public static IDisposable? Register(IGamePlay gamePlay)
        {
            _ = gamePlay.BattleSettlement;
            return null;
        }
    }
}

public static class BattleSettlementAttachment
{
    private static readonly ConditionalWeakTable<IGamePlay, BattleSettlement> _cache = [];

    extension(IGamePlay gamePlay)
    {
        public BattleSettlement BattleSettlement => _cache.GetOrAdd(gamePlay, static play => new(play));
    }
}
