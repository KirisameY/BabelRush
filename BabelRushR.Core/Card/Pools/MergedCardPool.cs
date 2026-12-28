using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

[TomlDerivedType<ICardPool>("core", "merged")]
public sealed record MergedCardPool(
    RegKey ID,
    ImmutableList<MergedCardPool.Entry>? Pools = null
) : ICardPool
{
    private bool _baking;
    private ICardPool? _cachedSource;
    private BakedCardPool? _cachedBaked;

    public ImmutableList<Entry> Pools { get; init; } = Pools ?? [];

    public BakedCardPool GetBaked()
    {
        // record with 会浅拷贝私有字段，用引用一致性避免复用旧实例的烘焙结果。
        if (_cachedBaked is not null && ReferenceEquals(_cachedSource, this))
            return _cachedBaked;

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

            var baked = BakedCardPool.Create(entries);
            _cachedSource = this;
            _cachedBaked = baked;
            return baked;
        }
        finally
        {
            _baking = false;
        }
    }

    public sealed record Entry(RegKey Pool, double Weight = 1.0);
}
