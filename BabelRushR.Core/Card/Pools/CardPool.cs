using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.Card.Pools;

[DataRegisterInitialize]
public static class CardPool
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(CardPool));

    public static ICardPool Fallback => PlaceHolderCardPool.Instance;

    public static IEnumerableRegistry<ICardPool> Registry { get; } =
        new RegistryBuilder<ICardPool>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, "CardPool"))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<ICardPool>("/card_pools", "card_pool", p => p.ID))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .BuildWithCodeRegistration();
}
