using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.Types;

public sealed class PlaceHolderEntityBehaviorType : IEntityBehaviorType
{
    private PlaceHolderEntityBehaviorType() { }

    public static PlaceHolderEntityBehaviorType Instance => field ??= new();

    public RegKey ID => field ??= RegKey.From("core", "404");

    public IEntityBehavior CreateBehavior() => PlaceHolderEntityBehavior.Instance;
}
