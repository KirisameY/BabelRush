using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Loot;

[TomlDerivedType<ILootTable>("core", "card_choice")]
public sealed record CardChoiceLootTable(
    RegKey ID,
    RegKey CardPool,
    int ChoiceCount = 3,
    int PickCount = 1,
    bool Unique = true
) : ILootTable
{
    private static readonly RegKey RandomScope = RegKey.From("core", "loot.card_pool");

    public IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay)
    {
        if (ChoiceCount <= 0 || PickCount <= 0) yield break;

        var pool = Card.Pools.CardPool.Registry[CardPool];
        var rolled = pool.GetBaked().Roll(gamePlay.Randoms.GetRandomizer(RandomScope), ChoiceCount, Unique);
        if (rolled.Count == 0) yield break;

        yield return new CardChoiceReward(
            [.. rolled.Select(static type => type.CreateCard())],
            Math.Min(PickCount, rolled.Count));
    }
}
