using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Loot;

[TomlPolymorphicType]
public interface ILootTable
{
    [Immutable] RegKey ID { get; }

    IEnumerable<IReward> GenerateRewards(IGamePlay gamePlay);
}
