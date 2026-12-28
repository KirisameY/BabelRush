using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

[TomlDerivedType<ICardPool>("core", "explicit")]
public sealed record ExplicitCardPool(
    RegKey ID,
    ImmutableList<ExplicitCardPool.Entry>? Cards = null
) : ICardPool
{
    private ICardPool? _cachedSource;
    private BakedCardPool? _cachedBaked;

    public ImmutableList<Entry> Cards { get; init; } = Cards ?? [];

    public BakedCardPool GetBaked()
    {
        // record with 会浅拷贝私有字段，用引用一致性避免复用旧实例的烘焙结果。
        if (_cachedBaked is not null && ReferenceEquals(_cachedSource, this))
            return _cachedBaked;

        var baked = BakedCardPool.Create(Cards.Select(static e => (CardType.Registry[e.Card], e.Weight)));
        _cachedSource = this;
        _cachedBaked = baked;
        return baked;
    }

    // 使用 class record 而非 record struct，让 Tomlyn 省略 weight 时走默认参数 Weight = 1.0。
    public sealed record Entry(RegKey Card, double Weight = 1.0);
}
