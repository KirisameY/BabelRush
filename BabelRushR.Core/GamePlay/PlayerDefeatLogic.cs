using BabelRushR.Core.Entity;

namespace BabelRushR.Core.GamePlay;

[GamePlayAttachedLogic]
public sealed class PlayerDefeatLogic : IGamePlayAttachedLogic
{
    public static IDisposable? Register(IGamePlay gamePlay)
    {
        gamePlay.EventBus.Subscribe<EntityDiedEvent>(e =>
        {
            if (ReferenceEquals(e.Entity, gamePlay.PlayerState.PCEntity))
                gamePlay.RequestFinish(GamePlayOutcome.Defeat);
        });
        return null;
    }
}
