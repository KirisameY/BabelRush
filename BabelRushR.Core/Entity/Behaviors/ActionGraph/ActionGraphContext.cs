using KirisameY.Randomizer;

namespace BabelRushR.Core.Entity.Behaviors.ActionGraph;

public readonly record struct ActionGraphContext(
    IEntity Entity,
    ActionGraphBehavior Behavior,
    IRandomizer Randomizer);
