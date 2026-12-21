using BabelRushR.Core.GamePlay;

using KirisameY.EventBus;

namespace BabelRushR.Core.App;

public abstract record AppEvent : BaseEvent;

public sealed record AppGamePlayStartedEvent(IGamePlay GamePlay) : AppEvent;

public sealed record AppGamePlayEndedEvent(IGamePlay GamePlay) : AppEvent;
