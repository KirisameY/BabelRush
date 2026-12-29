using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Features.Types;

public interface ICardFeatureType
{
    RegKey ID { get; }
    ICardFeature CreateFeature(int value);
}
