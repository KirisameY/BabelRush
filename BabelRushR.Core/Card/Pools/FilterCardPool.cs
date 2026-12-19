using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Pools;

public sealed record FilterCardPool(RegKey ID) : ICardPool
{
    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableHashSet<RegKey> IncludeTags { get; init; } = [];

    [TomlSingleOrArray]
    public ImmutableHashSet<RegKey> ExcludeTags { get; init; } = [];

    public BakedCardPool GetBaked()
    {
        List<ICardType> matched = [];
        foreach (var candidate in CardType.Registry.Values)
        {
            if (Matches(candidate))
                matched.Add(candidate);
        }

        // 按稳定 ID 排序，保证跨运行随机结果一致。
        matched.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.ID.FullName, b.ID.FullName));
        return BakedCardPool.Create(matched.Select(static c => (c, 1.0)));
    }

    private bool Matches(ICardType card)
    {
        foreach (var tag in IncludeTags)
        {
            if (!card.Tags.Contains(tag)) return false;
        }

        foreach (var tag in ExcludeTags)
        {
            if (card.Tags.Contains(tag)) return false;
        }

        return true;
    }
}
