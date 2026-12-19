using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.GamePlay;

[DataRegisterInitialize]
public static class GameStartInfo
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(GameStartInfo));

    public static IGameStartInfo Fallback => PlaceHolderGameStartInfo.Instance;

    public static IEnumerableRegistry<IGameStartInfo> Registry { get; } =
        new RegistryBuilder<IGameStartInfo>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, "GameStartInfo"))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<IGameStartInfo>("/game_start", "game_start", s => s.ID))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .Build();
}
