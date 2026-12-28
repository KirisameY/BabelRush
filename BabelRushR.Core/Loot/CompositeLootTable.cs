using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Loot;

[TomlDerivedType<ILootTable>("core", "composite")]
public sealed record CompositeLootTable(RegKey ID) : ILootTable
{
    private bool _generating;

    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray]
    public ImmutableList<RegKey> Tables { get; init; } = [];

    public IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay)
    {
        if (_generating)
            throw new InvalidOperationException($"Circular LootTable reference detected involving '{ID}'.");

        _generating = true;
        try
        {
            List<IReward> rewards = [];
            foreach (var tableId in Tables)
            {
                var table = LootTable.Registry[tableId];
                rewards.AddRange(table.GenerateRewards(gamePlay));
            }
            return rewards;
        }
        finally
        {
            _generating = false;
        }
    }
}
