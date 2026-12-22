using System.Collections.Immutable;

using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.NotifiableCollections.Collections;
using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public sealed record StartingDeckEntryViewModel(RegKey CardKey, int Count);

public sealed class GameStartOptionViewModel : ViewModelBase
{
    #region Construction

    public GameStartOptionViewModel(
        GameStartInfo source,
        Action<GameStartOptionViewModel>? onSelect = null)
    {
        Source    = source;
        _onSelect = onSelect;
        MaxHP     = ResolveMaxHP(source);

        var (deck, total) = AggregateDeck(source.StartingDeck);
        _startingDeck  = [.. deck];
        TotalCardCount = total;
    }

    private readonly Action<GameStartOptionViewModel>? _onSelect;

    #endregion


    #region Data & Selection

    public GameStartInfo Source { get; }

    public RegKey DisplayKey => Source.ID;

    public RegKey PlayerEntityKey => Source.PlayerEntity;

    public int MaxHP { get; }

    private readonly NotifiableList<StartingDeckEntryViewModel> _startingDeck;
    public IReadOnlyNotifiableList<StartingDeckEntryViewModel> StartingDeck =>
        field ??= _startingDeck.AsReadOnlyNotifiableList();

    public int TotalCardCount { get; }

    public bool IsSelected
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    public void Select() => _onSelect?.Invoke(this);

    private static int ResolveMaxHP(GameStartInfo source)
    {
        if (ReferenceEquals(source, GameStartInfos.Fallback))
            return PlaceHolderEntityType.Instance.CreateEntity().Health.MaxHP.Value;

        var entityType = EntityType.Registry[source.PlayerEntity];
        return entityType switch
        {
            DelayedRecordEntityType delayed => delayed.MaxHP,
            RecordEntityType record         => record.MaxHP,
            _                               => entityType.CreateEntity().Health.MaxHP.Value,
        };
    }

    private static (List<StartingDeckEntryViewModel> Deck, int Total) AggregateDeck(
        ImmutableList<GameStartInfo.CardEntry> entries)
    {
        var order = new List<RegKey>();
        var counts = new Dictionary<RegKey, int>();
        var total = 0;

        foreach (var entry in entries)
        {
            if (entry.Count <= 0) continue;

            if (counts.TryGetValue(entry.Card, out var current))
            {
                counts[entry.Card] = current + entry.Count;
            }
            else
            {
                order.Add(entry.Card);
                counts[entry.Card] = entry.Count;
            }

            total += entry.Count;
        }

        var deck = new List<StartingDeckEntryViewModel>(order.Count);
        foreach (var cardKey in order)
            deck.Add(new StartingDeckEntryViewModel(cardKey, counts[cardKey]));

        return (deck, total);
    }

    #endregion
}
