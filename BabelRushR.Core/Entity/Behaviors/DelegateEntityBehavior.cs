namespace BabelRushR.Core.Entity.Behaviors;

public class DelegateEntityBehavior(Action<IEntity, double> onUpdate) : IEntityBehavior
{
    public void Update(IEntity entity, double delta) => onUpdate.Invoke(entity, delta);
}
