using BabelRushR.Core.Common.Serializing;

using Tomlyn;
using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlTypeInfo<IActionTransition>]
public sealed class ActionTransitionTomlTypeInfo(TomlSerializerOptions options)
    : TomlTypeInfo<IActionTransition>(options), ICollectableTypeInfo<ActionTransitionTomlTypeInfo>
{
    public static ActionTransitionTomlTypeInfo Create(TomlSerializerOptions options) => new(options);

    public override IActionTransition? Read(TomlReader reader)
    {
        if (reader.TokenType is TomlTokenType.String)
        {
            var target = reader.GetString();
            reader.Read();
            return new FixedActionTransition(target);
        }

        if (reader.TokenType is not TomlTokenType.StartTable)
            throw reader.CreateException($"Expected a string or table for {nameof(IActionTransition)}, got {reader.TokenType}.");

        var fallbackOptions = CreateFallbackOptions(Options);
        var tableToml = ReadCurrentTableAsDocument(reader, fallbackOptions);
        // TomlTypeInfo.Read 约定返回时 reader 位于当前值之后的下一个 token。
        reader.Read();
        return TomlSerializer.Deserialize<IActionTransition>(tableToml, fallbackOptions);
    }

    public override void Write(TomlWriter writer, IActionTransition? value)
    {
        if (value is null) return;

        if (value is FixedActionTransition fixedTransition)
        {
            writer.WriteStringValue(fixedTransition.Target);
            return;
        }

        var fallbackOptions = CreateFallbackOptions(Options);
        var tableToml = TomlSerializer.Serialize(value, fallbackOptions);
        using var textReader = new StringReader(tableToml);
        var reader = TomlReader.Create(textReader, fallbackOptions);
        WriteDocumentAsCurrentTable(reader, writer);
    }

    private static TomlSerializerOptions CreateFallbackOptions(TomlSerializerOptions options) => options with
    {
        TypeInfoResolver = options.TypeInfoResolver is { } inner
            ? new ExcludingTypeInfoResolver(inner, typeof(IActionTransition))
            : null,
        // 外层可能是 ListedTomlDataRegistrant 的 WrapInRootKey，这里只反序列化单个子表。
        RootValueHandling = TomlRootValueHandling.Error,
    };

    private static string ReadCurrentTableAsDocument(TomlReader reader, TomlSerializerOptions options)
    {
        using var sw = new StringWriter();
        var writer = new TomlWriter(sw, options);

        writer.WriteStartDocument();
        CopyTableContents(reader, writer);
        writer.WriteEndDocument();

        return sw.ToString();
    }

    private static void WriteDocumentAsCurrentTable(TomlReader reader, TomlWriter writer)
    {
        if (!reader.Read() || reader.TokenType is not TomlTokenType.StartDocument)
            throw reader.CreateException("Expected StartDocument while writing action transition.");

        writer.WriteStartTable();
        CopyTableContents(reader, writer);
        writer.WriteEndTable();
    }

    private static void CopyTableContents(TomlReader reader, TomlWriter writer)
    {
        while (reader.Read())
        {
            if (reader.TokenType is TomlTokenType.EndTable or TomlTokenType.EndDocument)
                return;

            if (reader.TokenType is not TomlTokenType.PropertyName)
                throw reader.CreateException($"Expected PropertyName in table, got {reader.TokenType}.");

            writer.WritePropertyName(reader.PropertyName!);
            if (!reader.Read())
                throw reader.CreateException("Unexpected end of TOML stream after PropertyName.");

            CopyValue(reader, writer, insideArray: false);
        }
    }

    private static void CopyValue(TomlReader reader, TomlWriter writer, bool insideArray)
    {
        switch (reader.TokenType)
        {
            case TomlTokenType.String:
                writer.WriteStringValue(reader.GetString());
                break;
            case TomlTokenType.Integer:
                writer.WriteIntegerValue(reader.GetInt64());
                break;
            case TomlTokenType.Float:
                writer.WriteFloatValue(reader.GetDouble());
                break;
            case TomlTokenType.Boolean:
                writer.WriteBooleanValue(reader.GetBoolean());
                break;
            case TomlTokenType.DateTime:
                writer.WriteDateTimeValue(reader.GetTomlDateTime());
                break;
            case TomlTokenType.StartTable:
                if (insideArray) writer.WriteStartInlineTable();
                else writer.WriteStartTable();
                CopyTableContents(reader, writer);
                if (insideArray) writer.WriteEndInlineTable();
                else writer.WriteEndTable();
                break;
            case TomlTokenType.StartArray:
                writer.WriteStartArray();
                while (reader.Read() && reader.TokenType is not TomlTokenType.EndArray)
                    CopyValue(reader, writer, insideArray: true);
                writer.WriteEndArray();
                break;
            default:
                throw reader.CreateException($"Unexpected TOML token {reader.TokenType} while copying action transition.");
        }
    }

    private sealed class ExcludingTypeInfoResolver(ITomlTypeInfoResolver inner, Type excluded) : ITomlTypeInfoResolver
    {
        public TomlTypeInfo? GetTypeInfo(Type type, TomlSerializerOptions options) =>
            type == excluded ? null : inner.GetTypeInfo(type, options);
    }
}
