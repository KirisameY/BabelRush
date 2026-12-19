using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Pools;

public sealed class PlaceHolderCardPool : ICardPool
{
    private PlaceHolderCardPool() { }

    public static PlaceHolderCardPool Instance => field ??= new();

    public RegKey ID => field ??= RegKey.From("core", "404");

    public BakedCardPool GetBaked() => BakedCardPool.Empty;
}
