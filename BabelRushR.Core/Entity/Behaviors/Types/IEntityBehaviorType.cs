using BabelRushR.Core.Common;
using BabelRushR.Core.Entity.Behaviors.ActionGraph;

using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.Types;

[TomlPolymorphic]
[TomlDerivedType(typeof(ActionGraphBehaviorType), "action_graph")]
public interface IEntityBehaviorType
{
    [Immutable] RegKey ID { get; }

    IEntityBehavior CreateBehavior();
}
