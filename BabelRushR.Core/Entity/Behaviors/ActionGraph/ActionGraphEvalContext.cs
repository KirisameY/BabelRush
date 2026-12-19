using BabelRushR.Core.Battle;
using BabelRushR.Core.GamePlay;

using KirisameY.Randomizer;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public sealed class ActionGraphEvalContext(
    IGamePlay gamePlay,
    IEntity entity,
    string currentNodeId,
    int actionCount,
    double battleElapsed,
    string? consecutiveNodeId,
    int consecutiveCount,
    Func<int> getSequenceCursor,
    Action<int> setSequenceCursor,
    IRandomizer randomizer)
{
    public IGamePlay GamePlay => gamePlay;
    public IEntity Entity => entity;
    public string CurrentNodeId => currentNodeId;
    public int ActionCount => actionCount;
    public double BattleElapsed => battleElapsed;
    public string? ConsecutiveNodeId => consecutiveNodeId;
    public int ConsecutiveCount => consecutiveCount;
    public IRandomizer Randomizer => randomizer;

    public int GetSequenceCursor() => getSequenceCursor();
    public void SetSequenceCursor(int value) => setSequenceCursor(value);

    public IEntity? FindNearestOpponent()
    {
        var side = gamePlay.Battle.GetSideOf(entity);
        return gamePlay.Battle.GetSideEntities(side.Opponent)
                       ?.MinBy(e => Math.Abs(e.Position - entity.Position));
    }
}
