using System.Collections.Frozen;

using KirisameY.Registration.Data;

using Tomlyn;
using Tomlyn.Serialization;
using Tomlyn.Text;

namespace BabelRushR.Core.Common.Serializing;

internal sealed record PolymorphicBaseConfig(
    Type BaseType,
    string DiscriminatorPropertyName,
    FrozenDictionary<RegKey, Type> DerivedTypeByKey,
    FrozenDictionary<Type, RegKey> KeyByDerivedType,
    Type? DefaultDerivedType);

internal sealed class RegKeyPolymorphicTypeInfo<TBase>(TomlSerializerOptions options, PolymorphicBaseConfig config)
    : TomlTypeInfo<TBase>(options)
{
    public override bool WritesTable => true;

    private TomlTypeInfo RegKeyTypeInfo =>
        field ??= TomlTypeInfoHelper.ResolveTypeInfo(Options, typeof(RegKey));

    private TomlPolymorphicTypeInfo<TBase> WriterDelegate =>
        field ??= CreateWriterDelegate();

    public override TBase? Read(TomlReader reader)
    {
        if (reader.TokenType is not TomlTokenType.StartTable)
        {
            throw reader.CreateException(
                $"Expected a table for polymorphic type '{typeof(TBase).Name}', got {reader.TokenType}.");
        }

        // CaptureCurrentValueToBuffer 会把原 reader 推进到表后的下一个 token，满足 TomlTypeInfo.Read 契约。
        var buffer = TomlTypeInfoHelper.CaptureCurrentValueToBuffer(reader);

        var scanReader = TomlTypeInfoHelper.CreateReaderFromBuffer(buffer, filteredPropertyName: null);
        scanReader.Read(); // StartDocument
        scanReader.Read(); // StartTable
        var tableSpan = scanReader.CurrentSpan;
        scanReader.Read(); // 首个 PropertyName 或 EndTable

        RegKey? discriminator = null;
        TomlSourceSpan? discriminatorSpan = null;
        while (scanReader.TokenType is TomlTokenType.PropertyName)
        {
            var isDiscriminator = scanReader.PropertyNameEquals(config.DiscriminatorPropertyName);
            scanReader.Read();

            if (isDiscriminator)
            {
                if (discriminator is not null)
                {
                    throw scanReader.CreateException(
                        $"Duplicate type discriminator '{config.DiscriminatorPropertyName}' for polymorphic type '{typeof(TBase).Name}'.");
                }

                if (scanReader.TokenType is not TomlTokenType.String)
                {
                    throw scanReader.CreateException(
                        $"Expected a string for type discriminator '{config.DiscriminatorPropertyName}' of '{typeof(TBase).Name}', got {scanReader.TokenType}.");
                }

                // RegKeyTypeInfo.ReadAsObject 会推进 scanReader 到下一个 token，必须先保存 span 以保留精确行号。
                discriminatorSpan = scanReader.CurrentSpan;
                discriminator = (RegKey)RegKeyTypeInfo.ReadAsObject(scanReader)!;
            }
            else
            {
                scanReader.Skip();
            }
        }

        Type targetType;
        if (discriminator is { } key)
        {
            if (!config.DerivedTypeByKey.TryGetValue(key, out targetType!))
            {
                throw CreateException(
                    scanReader,
                    discriminatorSpan,
                    $"Unknown type discriminator '{key}' for polymorphic type '{typeof(TBase).Name}'.");
            }
        }
        else if (config.DefaultDerivedType is { } defaultType)
        {
            targetType = defaultType;
        }
        else
        {
            throw CreateException(
                scanReader,
                tableSpan,
                $"Missing type discriminator '{config.DiscriminatorPropertyName}' for polymorphic type '{typeof(TBase).Name}'.");
        }

        var replayReader = TomlTypeInfoHelper.CreateReaderFromBuffer(
            buffer,
            discriminator is not null ? config.DiscriminatorPropertyName : null);
        replayReader.Read(); // StartDocument
        replayReader.Read(); // StartTable
        return (TBase?)ResolveTargetTypeInfo(targetType).ReadAsObject(replayReader);
    }

    public override void Write(TomlWriter writer, TBase? value)
    {
        if (value is null) return;
        WriterDelegate.Write(writer, value);
    }

    private TomlTypeInfo ResolveTargetTypeInfo(Type targetType) =>
        targetType == typeof(TBase)
            ? TomlTypeInfoHelper.ResolveUnderlyingTypeInfo(Options, targetType)
            : TomlTypeInfoHelper.ResolveTypeInfo(Options, targetType);

    private TomlPolymorphicTypeInfo<TBase> CreateWriterDelegate()
    {
        var defaultType = config.DefaultDerivedType;
        var map = new Dictionary<string, TomlTypeInfo>(config.KeyByDerivedType.Count, StringComparer.Ordinal);
        foreach (var (derivedType, regKey) in config.KeyByDerivedType)
        {
            // Tomlyn 不允许同一派生类型同时注册在 map 与 defaultTypeInfo；兼任默认类型时写出省略鉴别器。
            if (derivedType == defaultType) continue;
            map[FormatDiscriminator(regKey)] = ResolveTargetTypeInfo(derivedType);
        }

        var defaultTypeInfo = defaultType is not null
            ? ResolveTargetTypeInfo(defaultType)
            : null;

        return new TomlPolymorphicTypeInfo<TBase>(
            Options,
            baseTypeInfo: null!,
            config.DiscriminatorPropertyName,
            map,
            defaultTypeInfo!,
            TomlUnknownDerivedTypeHandling.Fail);
    }

    private string FormatDiscriminator(RegKey key)
    {
        // 经 Options 自身的 RegKey 序列化管线写出并回读，避免与 RegKeyConverter 的内部默认命名空间耦合。
        using var sw = new StringWriter();
        var tempWriter = new TomlWriter(sw, Options);
        tempWriter.WriteStartDocument();
        tempWriter.WriteStartTable();
        tempWriter.WritePropertyName("k");
        RegKeyTypeInfo.Write(tempWriter, key);
        tempWriter.WriteEndTable();
        tempWriter.WriteEndDocument();

        var tempReader = TomlReader.Create(sw.ToString(), Options);
        tempReader.Read(); // StartDocument
        tempReader.Read(); // StartTable
        tempReader.Read(); // PropertyName "k"
        tempReader.Read(); // String value
        return tempReader.GetString();
    }

    private static TomlException CreateException(TomlReader reader, TomlSourceSpan? span, string message) =>
        span is { } s ? new TomlException(s, message) : reader.CreateException(message);
}
