using System.Collections.Immutable;

using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Pools;

[TomlDerivedType<ICardPool>("core", "filter")]
public sealed record FilterCardPool(RegKey ID) : ICardPool
{
    private ICardPool? _cachedSource;
    private BakedCardPool? _cachedBaked;

    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableHashSet<RegKey> IncludeTags { get; init; } = [];

    [TomlSingleOrArray]
    public ImmutableHashSet<RegKey> ExcludeTags { get; init; } = [];

    public BakedCardPool GetBaked()
    {
        // record with 会浅拷贝私有字段，用引用一致性避免复用旧实例的烘焙结果。
        if (_cachedBaked is not null && ReferenceEquals(_cachedSource, this))
            return _cachedBaked;

        List<ICardType> matched = [];
        foreach (var candidate in CardType.Registry.Values)
        {
            if (Matches(candidate))
                matched.Add(candidate);
        }

        // 按稳定 ID 排序，保证跨运行随机结果一致。
        matched.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.ID.FullName, b.ID.FullName));
        var baked = BakedCardPool.Create(matched.Select(static c => (c, 1.0)));
        _cachedSource = this;
        _cachedBaked = baked;
        return baked;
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
