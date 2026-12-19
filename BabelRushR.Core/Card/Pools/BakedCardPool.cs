using System.Collections.Immutable;
using System.Numerics;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record BakedCardPool
{
    public readonly record struct Entry(ICardType Card, double Weight, double CumulativeWeight);

    [ThreadStatic]
    private static SamplingScratch? _scratch;

    private BakedCardPool(ImmutableArray<Entry> entries) =>
        Entries = entries.IsDefault ? [] : entries;

    public static BakedCardPool Empty { get; } = new([]);

    public ImmutableArray<Entry> Entries { get; }

    public double TotalWeight => Entries.IsDefaultOrEmpty ? 0.0 : Entries[^1].CumulativeWeight;

    public static BakedCardPool Create(IEnumerable<(ICardType Card, double Weight)> entries)
    {
        List<(ICardType Card, double Weight)> aggregated = [];
        Dictionary<RegKey, int> indices = [];

        foreach (var (card, weight) in entries)
        {
            if (!double.IsFinite(weight) || weight <= 0) continue;

            if (indices.TryGetValue(card.ID, out var existingIndex))
            {
                var existing = aggregated[existingIndex];
                aggregated[existingIndex] = (existing.Card, existing.Weight + weight);
            }
            else
            {
                indices[card.ID] = aggregated.Count;
                aggregated.Add((card, weight));
            }
        }

        if (aggregated.Count == 0) return Empty;

        var builder = ImmutableArray.CreateBuilder<Entry>(aggregated.Count);
        var cumulative = 0.0;
        foreach (var (card, weight) in aggregated)
        {
            cumulative += weight;
            builder.Add(new Entry(card, weight, cumulative));
        }

        return new BakedCardPool(builder.MoveToImmutable());
    }

    public ICardType? RollOne(IRandomizer randomizer)
    {
        if (Entries.IsEmpty || TotalWeight <= 0) return null;

        var target = randomizer.NextDouble() * TotalWeight;
        var lo = 0;
        var hi = Entries.Length - 1;
        while (lo < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            if (Entries[mid].CumulativeWeight > target)
                hi = mid;
            else
                lo = mid + 1;
        }

        return Entries[lo].Card;
    }

    public IReadOnlyList<ICardType> Roll(IRandomizer randomizer, int count, bool unique = true)
    {
        if (count <= 0 || Entries.IsEmpty) return [];

        if (!unique)
        {
            var result = new List<ICardType>(count);
            for (var i = 0; i < count; i++)
            {
                if (RollOne(randomizer) is not { } card) break;
                result.Add(card);
            }
            return result;
        }

        return RollUnique(randomizer, count);
    }

    private IReadOnlyList<ICardType> RollUnique(IRandomizer randomizer, int count)
    {
        var n = Entries.Length;
        if (count >= n)
        {
            var all = new ICardType[n];
            for (var i = 0; i < n; i++) all[i] = Entries[i].Card;
            for (var i = n - 1; i > 0; i--)
            {
                var j = randomizer.NextI32(i + 1);
                (all[i], all[j]) = (all[j], all[i]);
            }
            return all;
        }

        var scratch = _scratch ??= new SamplingScratch();
        var removed = scratch.Removed;
        var picked = scratch.Picked;
        var result = new List<ICardType>(count);

        try
        {
            var totalRem = TotalWeight;
            var maxStep = 1 << BitOperations.Log2((uint)n);

            for (var draw = 0; draw < count && totalRem > 0; draw++)
            {
                var chosen = 0;
                for (var attempt = 0; attempt < 16; attempt++)
                {
                    var r = randomizer.NextDouble() * totalRem;
                    var pos = 0;
                    var acc = 0.0;

                    for (var step = maxStep; step > 0; step >>= 1)
                    {
                        var nxt = pos + step;
                        if (nxt > n) continue;

                        var blockOrig = GetPrefix(nxt) - GetPrefix(pos);
                        var blockRem = Math.Max(0.0, blockOrig - removed.GetValueOrDefault(nxt));
                        if (acc + blockRem <= r)
                        {
                            acc += blockRem;
                            pos = nxt;
                        }
                    }

                    var candidate = pos + 1;
                    if (candidate <= n && picked.Add(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }

                // 浮点累积误差极端情况下兜底，确保不越界且不重复。
                if (chosen == 0)
                {
                    for (var k = 1; k <= n; k++)
                    {
                        if (picked.Add(k))
                        {
                            chosen = k;
                            break;
                        }
                    }
                }

                if (chosen == 0) break;

                var entry = Entries[chosen - 1];
                result.Add(entry.Card);
                totalRem -= entry.Weight;

                for (var idx = chosen; idx <= n; idx += idx & -idx)
                    removed[idx] = removed.GetValueOrDefault(idx) + entry.Weight;
            }
        }
        finally
        {
            removed.Clear();
            picked.Clear();
        }

        return result;
    }

    private double GetPrefix(int k) => k == 0 ? 0.0 : Entries[k - 1].CumulativeWeight;

    private sealed class SamplingScratch
    {
        public Dictionary<int, double> Removed { get; } = [];
        public HashSet<int> Picked { get; } = [];
    }
}
