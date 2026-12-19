using System.Collections.Immutable;

using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Loot;

public sealed record CompositeLootTable(RegKey ID) : ILootTable
{
    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableList<RegKey> Tables { get; init; } = [];

    public IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay) =>
        GenerateRewardsCore(gamePlay, []);

    private IEnumerable<IReward> GenerateRewardsCore(IGamePlay gamePlay, HashSet<RegKey> visited)
    {
        if (!visited.Add(ID)) yield break;
        try
        {
            foreach (var tableId in Tables)
            {
                var table = LootTable.Registry[tableId];
                var rewards = table is CompositeLootTable composite
                    ? composite.GenerateRewardsCore(gamePlay, visited)
                    : table.GenerateRewards(gamePlay);
                foreach (var reward in rewards)
                    yield return reward;
            }
        }
        finally
        {
            visited.Remove(ID);
        }
    }
}
