using BabelRushR.Core.Common.Serializing;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

[TomlPolymorphicType<DelayedRecordCardType>]
public interface ICardType
{
    RegKey ID { get; }

    IReadOnlySet<RegKey> Tags { get; }

    ICard CreateCard();
}