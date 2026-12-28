using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

[TomlPolymorphicType]
public interface ICardPool
{
    [Immutable] RegKey ID { get; }

    BakedCardPool GetBaked();
}
