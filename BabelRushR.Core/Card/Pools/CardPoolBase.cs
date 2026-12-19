using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public abstract record CardPoolBase(RegKey ID) : ICardPool
{
    public IReadOnlyList<ICardType> Roll(IRandomizer randomizer, int count, bool unique = true)
    {
        if (count <= 0) return [];

        HashSet<RegKey>? excluded = unique ? [] : null;
        HashSet<RegKey> visited = [];
        List<ICardType> result = new(count);

        for (var i = 0; i < count; i++)
        {
            if (!TryRollOne(randomizer, excluded, visited, out var card)) break;
            result.Add(card);
            excluded?.Add(card.ID);
        }

        return result;
    }

    internal abstract bool HasAvailable(ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools);

    internal abstract bool TryRollOne(
        IRandomizer randomizer,
        ISet<RegKey>? excludedCardIds,
        ISet<RegKey> visitedPools,
        [MaybeNullWhen(false)] out ICardType card);
}
