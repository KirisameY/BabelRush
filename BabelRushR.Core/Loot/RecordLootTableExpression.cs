using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;

using JetBrains.Annotations;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Loot;

public sealed record RecordLootTableExpression(params ImmutableList<ILootTable> Tables) : ILootTableExpression
{
    public IEnumerable<ILootTable> GetLootTables() => Tables;
}

[TomlDerivedType<ILootTableExpression>("core", "id")]
public sealed record DelayedRecordLootTableExpression : ILootTableExpression
{
    // Tomlyn 走主构造参数绑定时会忽略属性上的 [TomlSingleOrArray]，因此保持为独立 init 属性。
    [TomlSingleOrArray, UsedImplicitly]
    public ImmutableList<RegKey> Tables { get; init; } = [];

    public IEnumerable<ILootTable> GetLootTables() => Tables.Select(static id => LootTable.Registry[id]);
}