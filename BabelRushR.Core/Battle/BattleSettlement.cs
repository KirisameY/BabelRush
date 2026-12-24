using System.Collections.Immutable;
using System.Runtime.CompilerServices;

using BabelRushR.Core.Card;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.Loot;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Battle;

public sealed class BattleSettlement(IGamePlay gamePlay) : ObservableObject
{
    private readonly NotifiableList<IReward> _pendingRewards = [];

    public IReadOnlyNotifiableList<IReward> PendingRewards => field ??= _pendingRewards.AsReadOnlyNotifiableList();

    public bool IsActive => _pendingRewards.Count > 0;

    public bool TryClaimCardChoice(CardChoiceReward reward, ICard chosenCard, CardPile targetPile = CardPile.Draw)
    {
        var index = _pendingRewards.IndexOf(reward);
        if (index < 0 || !reward.Choices.Contains(chosenCard)) return false;

        gamePlay.PlayerState.CardDeck.AddCard(chosenCard, targetPile);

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
        gamePlay.EventBus.Publish(new BattleSettlementCompletedEvent());
    }

    private void RemoveRewardAt(int index)
    {
        _pendingRewards.RemoveAt(index);
        if (_pendingRewards.Count == 0)
        {
            OnPropertyChanged(nameof(IsActive));
            gamePlay.EventBus.Publish(new BattleSettlementCompletedEvent());
        }
    }

    internal void Schedule(ImmutableArray<ILootTable> lootTables)
    {
        if (lootTables.IsDefaultOrEmpty) return;
        gamePlay.Defer(() => OpenSettlement(lootTables));
    }

    private void OpenSettlement(ImmutableArray<ILootTable> lootTables)
    {
        if (gamePlay.Disposed || !gamePlay.PlayerState.PCEntity.IsAlive) return;

        List<IReward> generated = [];
        foreach (var table in lootTables)
        {
            foreach (var reward in table.GenerateRewards(gamePlay))
                generated.Add(reward);
        }

        if (generated.Count == 0) return;

        var wasActive = IsActive;
        foreach (var reward in generated)
            _pendingRewards.Add(reward);
        if (!wasActive) OnPropertyChanged(nameof(IsActive));

        gamePlay.EventBus.Publish(new BattleSettlementStartedEvent([.. generated]));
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
