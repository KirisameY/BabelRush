using BabelRushR.Core.Common;
using BabelRushR.Core.Data;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.GamePlay;

[DataRegisterInitialize]
public class GameStartInfos
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(GameStartInfos));

    public static GameStartInfo Fallback { get; } = new(
        RegKey.From("core", "404"),
        PlaceHolderEntityType.Instance.ID,
        PlaceHolderLevelDefinition.Instance.ID
    );

    public static IEnumerableRegistry<GameStartInfo> Registry { get; } =
        new RegistryBuilder<GameStartInfo>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, nameof(GameStartInfo)))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<GameStartInfo>("/game_start", "game_start", s => s.ID))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .BuildWithCodeRegistration();
}