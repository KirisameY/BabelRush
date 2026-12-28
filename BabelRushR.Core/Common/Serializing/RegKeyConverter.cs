using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Common.Serializing;

public class RegKeyConverter(string? defaultNameSpace = null) : TomlConverter<RegKey>
{
    public override RegKey Read(TomlReader reader)
    {
        var raw = reader.GetString();
        return raw.Split(':') switch
        {
            [var ns, var k] when !string.IsNullOrWhiteSpace(ns) && !string.IsNullOrWhiteSpace(k)
                => RegKey.From(ns, k),
            [var k] when defaultNameSpace is not null && !string.IsNullOrWhiteSpace(k)
                => RegKey.From(defaultNameSpace, k),
            _ => throw reader.CreateException($"invalid RegKey string: '{raw}'")
        };
    }

    public override void Write(TomlWriter writer, RegKey value)
    {
        writer.WriteStringValue(value.NameSpace == defaultNameSpace ? value.Key : value.FullName);
    }

    public static RegKeyConverter Default { get; } = new();
}
