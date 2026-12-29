using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.Card.Features.Types;

[DataRegisterInitialize]
public static class CardFeatureType
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(CardFeatureType));

    public static ICardFeatureType Fallback => PlaceHolderCardFeatureType.Instance;

    public static IEnumerableRegistry<ICardFeatureType> Registry { get; } =
        new RegistryBuilder<ICardFeatureType>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, "CardFeatureType"))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .BuildWithCodeRegistration();
}
