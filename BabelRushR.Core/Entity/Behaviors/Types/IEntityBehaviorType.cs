using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.Types;

[TomlPolymorphicType]
public interface IEntityBehaviorType
{
    [Immutable] RegKey ID { get; }

    IEntityBehavior CreateBehavior();
}
