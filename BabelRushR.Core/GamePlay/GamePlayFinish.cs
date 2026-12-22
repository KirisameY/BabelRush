namespace BabelRushR.Core.GamePlay;

public enum GamePlayOutcome
{
    Victory,
    Defeat,
}

public sealed record GamePlayResult(
    GamePlayOutcome Outcome,
    ulong Seed,
    double ElapsedTime
);
