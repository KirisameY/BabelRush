using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.Entity.Behaviors.Types;

[DataRegisterInitialize]
public static class EntityBehaviorType
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(EntityBehaviorType));

    public static IEntityBehaviorType Fallback => PlaceHolderEntityBehaviorType.Instance;

    public static IEnumerableRegistry<IEntityBehaviorType> Registry { get; } =
        new RegistryBuilder<IEntityBehaviorType>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, "EntityBehaviorType"))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<IEntityBehaviorType>("/behaviors", "behavior", b => b.ID))
           .AddRegistrant(ConstantEntityBehaviorTypes.Registrant)
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .BuildWithCodeRegistration();
}
