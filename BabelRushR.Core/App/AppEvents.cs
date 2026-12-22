using KirisameY.EventBus;

namespace BabelRushR.Core.App;

public abstract record AppEvent : BaseEvent;

public sealed record AppStateChangedEvent(IAppState? OldState, IAppState? NewState) : AppEvent;
