using KirisameY.Registration.Data;

using Tomlyn.Serialization;

namespace BabelRushR.Core.Card.Types;

[TomlPolymorphic]
[TomlDerivedType(typeof(DelayedRecordCardType))]
public interface ICardType
{
    RegKey ID { get; }

    IReadOnlySet<RegKey> Tags { get; }

    ICard CreateCard();
}