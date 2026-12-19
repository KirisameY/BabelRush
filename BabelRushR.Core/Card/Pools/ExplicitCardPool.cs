using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record ExplicitCardPool(
    RegKey ID,
    ImmutableList<ExplicitCardPool.Entry>? Cards = null
) : CardPoolBase(ID)
{
    public ImmutableList<Entry> Cards { get; init; } = Cards ?? [];

    internal override bool HasAvailable(ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools)
    {
        foreach (var entry in Cards)
        {
            if (!IsEligible(entry, excludedCardIds)) continue;
            return true;
        }
        return false;
    }

    internal override bool TryRollOne(
        IRandomizer randomizer,
        ISet<RegKey>? excludedCardIds,
        ISet<RegKey> visitedPools,
        [MaybeNullWhen(false)] out ICardType card)
    {
        List<Entry> candidates = [];
        var totalWeight = 0.0;
        foreach (var entry in Cards)
        {
            if (!IsEligible(entry, excludedCardIds)) continue;
            candidates.Add(entry);
            totalWeight += entry.Weight;
        }

        if (candidates.Count == 0)
        {
            card = null;
            return false;
        }

        var roll = randomizer.NextDouble() * totalWeight;
        var cumulative = 0.0;
        var chosen = candidates[^1];
        foreach (var entry in candidates)
        {
            cumulative += entry.Weight;
            if (roll < cumulative)
            {
                chosen = entry;
                break;
            }
        }

        card = CardType.Registry[chosen.Card];
        return true;
    }

    private static bool IsEligible(Entry entry, ISet<RegKey>? excludedCardIds) =>
        double.IsFinite(entry.Weight)
        && entry.Weight > 0
        && excludedCardIds?.Contains(entry.Card) != true;

    // 使用 class record 而非 record struct，让 Tomlyn 省略 weight 时走默认参数 Weight = 1.0。
    public sealed record Entry(RegKey Card, double Weight = 1.0);
}
