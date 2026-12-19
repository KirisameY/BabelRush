using BabelRushR.Core.Common.Serializing;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlConverterFor]
public sealed class InterruptTriggerModeConverter : TomlConverter<InterruptTriggerMode>
{
    public override InterruptTriggerMode Read(TomlReader reader)
    {
        var raw = reader.GetString();
        return raw.ToLowerInvariant() switch
        {
            "once"     => InterruptTriggerMode.Once,
            "edge"     => InterruptTriggerMode.Edge,
            "cooldown" => InterruptTriggerMode.Cooldown,
            _          => throw reader.CreateException($"Invalid {nameof(InterruptTriggerMode)} value: '{raw}'.")
        };
    }

    public override void Write(TomlWriter writer, InterruptTriggerMode value) => writer.WriteStringValue(value switch
    {
        InterruptTriggerMode.Once     => "once",
        InterruptTriggerMode.Edge     => "edge",
        InterruptTriggerMode.Cooldown => "cooldown",
        _                             => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    });
}
