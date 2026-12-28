using System.Collections.Immutable;

using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Level;

[TomlDerivedType<IRoomDefinition>("core", "record")]
public record RecordRoomDefinition(RegKey ID, double Length, ImmutableList<RecordRoomDefinition.Content>? Contents = null) : IRoomDefinition
{
    public ImmutableList<Content> Contents { get; } = Contents ?? [];

    public IEnumerable<RoomContent> CreateContents()
    {
        return Contents.SelectMany(static c => c.Object.CreateObjects().Select(o => new RoomContent(o.Object, c.Offset + o.Offset)));
    }

    public readonly record struct Content(ISceneObjectExpression Object, double Offset);
}