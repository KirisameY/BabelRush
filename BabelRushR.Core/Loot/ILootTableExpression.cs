using Tomlyn.Serialization;

namespace BabelRushR.Core.Loot;

[TomlPolymorphic]
[TomlDerivedType(typeof(DelayedRecordLootTableExpression), "id")]
public interface ILootTableExpression
{
    IEnumerable<ILootTable> GetLootTables();
}