using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity.Behaviors.Types;

public class DelegateEntityBehaviorType(RegKey id, Func<IEntityBehavior> factory) : IEntityBehaviorType
{
    public DelegateEntityBehaviorType(RegKey id, Action<IEntity, double> onUpdate)
        : this(id, () => new DelegateEntityBehavior(onUpdate)) { }

    public static DelegateEntityBehaviorType FromFactory(RegKey id, Func<Action<IEntity, double>> factory) =>
        new(id, () => new DelegateEntityBehavior(factory()));

    public RegKey ID => id;

    public IEntityBehavior CreateBehavior() => factory.Invoke();
}
