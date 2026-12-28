using BabelRushR.Core.Common;
using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Level;

[TomlPolymorphicType<RecordRoomDefinition>]
public interface IRoomDefinition
{
    [Immutable] RegKey ID { get; }

    [Immutable] double Length { get; }

    IEnumerable<RoomContent> CreateContents();
}