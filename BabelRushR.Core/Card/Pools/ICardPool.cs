using BabelRushR.Core.Card.Types;
using BabelRushR.Core.Common;

using KirisameY.Randomizer;
using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Pools;

[TomlPolymorphic]
[TomlDerivedType(typeof(ExplicitCardPool), "explicit")]
[TomlDerivedType(typeof(FilterCardPool), "filter")]
[TomlDerivedType(typeof(MergedCardPool), "merged")]
public interface ICardPool
{
    [Immutable] RegKey ID { get; }

    IReadOnlyList<ICardType> Roll(IRandomizer randomizer, int count, bool unique = true);
}
