using BabelRushR.Core.Card;
using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.GamePlay;

[TomlPolymorphic]
[TomlDerivedType(typeof(RecordGameStartInfo))]
public interface IGameStartInfo
{
    [Immutable] RegKey ID { get; }

    IEntity CreatePlayerEntity();

    IEnumerable<ICard> CreateStartingCards();

    ILevelDefinition GetInitialLevel();
}
