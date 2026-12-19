using BabelRushR.Core.Common.Serializing;

using Tomlyn;
using Tomlyn.Serialization;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

[TomlTypeInfo<IActionTransition>]
public sealed class ActionTransitionTomlTypeInfo(TomlSerializerOptions options)
    : TomlTypeInfo<IActionTransition>(options), ICollectableTypeInfo<ActionTransitionTomlTypeInfo>
{
    public static ActionTransitionTomlTypeInfo Create(TomlSerializerOptions options) => new(options);

    private TomlTypeInfo Fallback => field ??= TomlTypeInfoHelper.ResolveFallbackTypeInfo(Options, typeof(IActionTransition));

    public override IActionTransition? Read(TomlReader reader)
    {
        if (reader.TokenType is TomlTokenType.String)
        {
            var target = reader.GetString();
            // TomlTypeInfo.Read 约定返回时 reader 位于当前值之后的下一个 token。
            reader.Read();
            return new FixedActionTransition(target);
        }

        if (reader.TokenType is TomlTokenType.StartTable)
            return (IActionTransition?)Fallback.ReadAsObject(reader);

        throw reader.CreateException($"Expected a string or table for {nameof(IActionTransition)}, got {reader.TokenType}.");
    }

    public override void Write(TomlWriter writer, IActionTransition? value)
    {
        if (value is null) return;

        if (value is FixedActionTransition fixedTransition)
        {
            writer.WriteStringValue(fixedTransition.Target);
            return;
        }

        Fallback.Write(writer, value);
    }
}
