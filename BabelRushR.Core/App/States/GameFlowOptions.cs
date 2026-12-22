using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.App.States;

public sealed record GameFlowOptions(
    Func<ulong, GameStartInfo, IGamePlay>? GamePlayFactory = null,
    Func<IEnumerable<GameStartInfo>>? StartInfosProvider = null,
    Func<RegKey, IEntityType>? EntityTypeResolver = null,
    Func<ulong>? RandomSeedFactory = null)
{
    public static GameFlowOptions Default { get; } = new();

    public IGamePlay CreateGamePlay(ulong seed, GameStartInfo startInfo) =>
        (GamePlayFactory ?? CommonGamePlay.Create)(seed, startInfo);

    public IEnumerable<GameStartInfo> GetStartInfos() =>
        (StartInfosProvider ?? (() => GameStartInfos.Registry.Values))();

    public IEntityType ResolveEntityType(RegKey key) =>
        (EntityTypeResolver ?? (id => EntityType.Registry[id]))(key);

    public ulong NextRandomSeed() =>
        (RandomSeedFactory ?? DefaultRandomSeed)();

    private static ulong DefaultRandomSeed() => unchecked((ulong)Random.Shared.NextInt64());
}
