using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Loot;

[TomlPolymorphic]
[TomlDerivedType(typeof(CardChoiceLootTable), "card_choice")]
[TomlDerivedType(typeof(CompositeLootTable), "composite")]
public interface ILootTable
{
    [Immutable] RegKey ID { get; }

    IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay);
}
