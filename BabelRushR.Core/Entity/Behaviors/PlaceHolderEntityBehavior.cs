namespace BabelRushR.Core.Entity.Behaviors;

public sealed class PlaceHolderEntityBehavior : IEntityBehavior
{
    private PlaceHolderEntityBehavior() { }

    public static PlaceHolderEntityBehavior Instance => field ??= new();

    public void Update(IEntity entity, double delta) { }
}
