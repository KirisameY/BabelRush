using BabelRushR.Core.Common;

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

    BakedCardPool GetBaked();
}
