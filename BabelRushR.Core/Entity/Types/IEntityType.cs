using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Types;

[TomlPolymorphicType<DelayedRecordEntityType>]
public interface IEntityType
{
    [Immutable] public RegKey ID { get; }

    public IEntity CreateEntity();
}