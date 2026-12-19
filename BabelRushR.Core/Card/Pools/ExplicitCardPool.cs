using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record ExplicitCardPool(
    RegKey ID,
    ImmutableList<ExplicitCardPool.Entry>? Cards = null
) : ICardPool
{
    public ImmutableList<Entry> Cards { get; init; } = Cards ?? [];

    public BakedCardPool GetBaked() =>
        BakedCardPool.Create(Cards.Select(static e => (CardType.Registry[e.Card], e.Weight)));

    // 使用 class record 而非 record struct，让 Tomlyn 省略 weight 时走默认参数 Weight = 1.0。
    public sealed record Entry(RegKey Card, double Weight = 1.0);
}
