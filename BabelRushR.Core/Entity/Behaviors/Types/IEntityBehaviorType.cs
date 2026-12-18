using BabelRushR.Core.Common;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.Types;

[TomlPolymorphic]
public interface IEntityBehaviorType
{
    [Immutable] RegKey ID { get; }

    IEntityBehavior CreateBehavior();
}
