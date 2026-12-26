using KirisameY.Registration.Data;

namespace BabelRushR.Core.Loot;

public sealed record RecordLootTableExpression(ILootTable Table) : ILootTableExpression
{
    public IEnumerable<ILootTable> GetLootTables() => [Table];
}

public sealed record DelayedRecordLootTableExpression(RegKey Id) : ILootTableExpression
{
    public IEnumerable<ILootTable> GetLootTables() => [LootTable.Registry[Id]];
}
