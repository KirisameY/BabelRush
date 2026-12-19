using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Pools;

public sealed record FilterCardPool(RegKey ID) : CardPoolBase(ID)
{
    // Tomlyn 仅从属性读取 [TomlSingleOrArray]，不能放在主构造位置参数上。
    [TomlSingleOrArray]
    public ImmutableList<RegKey> IncludeTags { get; init; } = [];

    [TomlSingleOrArray]
    public ImmutableList<RegKey> ExcludeTags { get; init; } = [];

    internal override bool HasAvailable(ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools)
    {
        foreach (var candidate in CardType.Registry.Values)
        {
            if (Matches(candidate, excludedCardIds)) return true;
        }
        return false;
    }

    internal override bool TryRollOne(
        IRandomizer randomizer,
        ISet<RegKey>? excludedCardIds,
        ISet<RegKey> visitedPools,
        [MaybeNullWhen(false)] out ICardType card)
    {
        List<ICardType> candidates = [];
        foreach (var candidate in CardType.Registry.Values)
        {
            if (Matches(candidate, excludedCardIds))
                candidates.Add(candidate);
        }

        if (candidates.Count == 0)
        {
            card = null;
            return false;
        }

        // 按稳定 ID 排序，保证跨运行随机结果一致。
        candidates.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.ID.FullName, b.ID.FullName));
        card = candidates[randomizer.NextI32(candidates.Count)];
        return true;
    }

    private bool Matches(ICardType card, ISet<RegKey>? excludedCardIds)
    {
        if (excludedCardIds?.Contains(card.ID) == true) return false;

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
