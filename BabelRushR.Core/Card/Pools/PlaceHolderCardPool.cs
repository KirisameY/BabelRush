using System.Diagnostics.CodeAnalysis;

using BabelRushR.Core.Card.Types;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed record PlaceHolderCardPool : CardPoolBase
{
    private PlaceHolderCardPool() : base(RegKey.From("core", "404")) { }

    public static PlaceHolderCardPool Instance => field ??= new();

    internal override bool HasAvailable(ISet<RegKey>? excludedCardIds, ISet<RegKey> visitedPools) => false;

    internal override bool TryRollOne(
        IRandomizer randomizer,
        ISet<RegKey>? excludedCardIds,
        ISet<RegKey> visitedPools,
        [MaybeNullWhen(false)] out ICardType card)
    {
        card = null;
        return false;
    }
}
