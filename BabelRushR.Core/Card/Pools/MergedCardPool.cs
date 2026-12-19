using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record MergedCardPool(
    RegKey ID,
    ImmutableList<MergedCardPool.Entry>? Pools = null
) : CardPoolBase(ID)
{
    public ImmutableList<Entry> Pools { get; init; } = Pools ?? [];

    internal override bool HasAvailable(ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools)
    {
        if (!visitedPools.Add(ID)) return false;
        try
        {
            foreach (var entry in Pools)
            {
                if (!double.IsFinite(entry.Weight) || entry.Weight <= 0) continue;
                var pool = CardPool.Registry[entry.Pool];
                if (IsPoolAvailable(pool, excludedCardIds, visitedPools)) return true;
            }
            return false;
        }
        finally
        {
            visitedPools.Remove(ID);
        }
    }

    internal override bool TryRollOne(
        IRandomizer randomizer,
        ISet<RegKey>? excludedCardIds,
        ISet<RegKey> visitedPools,
        [MaybeNullWhen(false)] out ICardType card)
    {
        card = null;
        if (!visitedPools.Add(ID)) return false;
        try
        {
            List<(ICardPool Pool, double Weight)> candidates = [];
            var totalWeight = 0.0;
            foreach (var entry in Pools)
            {
                if (!double.IsFinite(entry.Weight) || entry.Weight <= 0) continue;
                var pool = CardPool.Registry[entry.Pool];
                if (!IsPoolAvailable(pool, excludedCardIds, visitedPools)) continue;
                candidates.Add((pool, entry.Weight));
                totalWeight += entry.Weight;
            }

            if (candidates.Count == 0) return false;

            var roll = randomizer.NextDouble() * totalWeight;
            var cumulative = 0.0;
            var chosen = candidates[^1].Pool;
            foreach (var (pool, weight) in candidates)
            {
                cumulative += weight;
                if (roll < cumulative)
                {
                    chosen = pool;
                    break;
                }
            }

            if (chosen is CardPoolBase poolBase)
                return poolBase.TryRollOne(randomizer, excludedCardIds, visitedPools, out card);

            var rolled = chosen.Roll(randomizer, 1, unique: excludedCardIds is not null);
            if (rolled.Count == 0) return false;
            card = rolled[0];
            return true;
        }
        finally
        {
            visitedPools.Remove(ID);
        }
    }

    private static bool IsPoolAvailable(ICardPool pool, ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools)
    {
        if (visitedPools.Contains(pool.ID)) return false;
        return pool is not CardPoolBase poolBase || poolBase.HasAvailable(excludedCardIds, visitedPools);
    }

    public sealed record Entry(RegKey Pool, double Weight = 1.0);
}
