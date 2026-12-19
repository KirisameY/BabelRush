using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Loot;

public sealed class PlaceHolderLootTable : ILootTable
{
    private PlaceHolderLootTable() { }

    public static PlaceHolderLootTable Instance => field ??= new();

    public RegKey ID => field ??= RegKey.From("core", "404");

    public IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay) => [];
}
