using BabelRushR.Core.Common.Serializing;

namespace BabelRushR.Core.Loot;

[TomlPolymorphicType]
public interface ILootTableExpression
{
    IEnumerable<ILootTable> GetLootTables();
}