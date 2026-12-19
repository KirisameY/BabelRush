using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record MergedCardPool(
    RegKey ID,
    ImmutableList<MergedCardPool.Entry>? Pools = null
) : ICardPool
{
    private bool _baking;

    public ImmutableList<Entry> Pools { get; init; } = Pools ?? [];

    public BakedCardPool GetBaked()
    {
        if (_baking)
            throw new InvalidOperationException($"Circular CardPool reference detected involving '{ID}'.");

        _baking = true;
        try
        {
            List<(ICardType Card, double Weight)> entries = [];
            foreach (var entry in Pools)
            {
                if (!double.IsFinite(entry.Weight) || entry.Weight <= 0) continue;

                var sub = CardPool.Registry[entry.Pool].GetBaked();
                if (sub.TotalWeight <= 0) continue;

                var scale = entry.Weight / sub.TotalWeight;
                foreach (var subEntry in sub.Entries)
                    entries.Add((subEntry.Card, subEntry.Weight * scale));
            }

            return BakedCardPool.Create(entries);
        }
        finally
        {
            _baking = false;
        }
    }

    public sealed record Entry(RegKey Pool, double Weight = 1.0);
}
