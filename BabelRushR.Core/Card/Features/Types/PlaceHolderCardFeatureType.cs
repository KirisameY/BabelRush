using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Features.Types;

public class PlaceHolderCardFeatureType : ICardFeatureType
{
    private PlaceHolderCardFeatureType() { }
    public static PlaceHolderCardFeatureType Instance => field ??= new();

    public RegKey ID => field ??= RegKey.From("core", "404");

    public ICardFeature CreateFeature(int value) => new CommonCardFeature(ID);
}
