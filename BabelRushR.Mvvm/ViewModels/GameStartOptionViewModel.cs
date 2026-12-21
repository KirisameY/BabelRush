using System.Collections.Immutable;

using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

public sealed record StartingDeckEntryViewModel(RegKey CardKey, int Count);

public sealed class GameStartOptionViewModel
{
    public GameStartOptionViewModel(GameStartInfo source, Func<RegKey, IEntityType>? entityTypeResolver = null)
    {
        Source = source;
        MaxHP  = ResolveMaxHP(source, entityTypeResolver);

        var (deck, total) = AggregateDeck(source.StartingDeck);
        StartingDeck   = deck;
        TotalCardCount = total;
    }

    public GameStartInfo Source { get; }

    public RegKey DisplayKey => Source.ID;

    public RegKey PlayerEntityKey => Source.PlayerEntity;

    public int MaxHP { get; }

    public ImmutableArray<StartingDeckEntryViewModel> StartingDeck { get; }

    public int TotalCardCount { get; }

    private static int ResolveMaxHP(GameStartInfo source, Func<RegKey, IEntityType>? entityTypeResolver)
    {
        if (ReferenceEquals(source, GameStartInfos.Fallback))
            return PlaceHolderEntityType.Instance.CreateEntity().Health.MaxHP.Value;

        var entityType = (entityTypeResolver ?? (key => EntityType.Registry[key]))(source.PlayerEntity);
        return entityType switch
        {
            DelayedRecordEntityType delayed => delayed.MaxHP,
            RecordEntityType record         => record.MaxHP,
            _                               => entityType.CreateEntity().Health.MaxHP.Value,
        };
    }

    private static (ImmutableArray<StartingDeckEntryViewModel> Deck, int Total) AggregateDeck(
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

        var builder = ImmutableArray.CreateBuilder<StartingDeckEntryViewModel>(order.Count);
        foreach (var cardKey in order)
            builder.Add(new StartingDeckEntryViewModel(cardKey, counts[cardKey]));

        return (builder.MoveToImmutable(), total);
    }
}
