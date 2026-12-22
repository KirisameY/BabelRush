using System.ComponentModel;

using BabelRushR.Core.Common;

using KirisameY.EventBus;

namespace BabelRushR.Core.App;

public interface IApp : INotifyPropertyChanged, IUpdatable, IDisposable
{
    [Immutable] IEventBus<AppEvent> EventBus { get; }

    IAppState? CurrentState { get; }

    void TransitionTo(IAppState next);

    void RequestQuit();

    event Action? QuitRequested;

    bool Disposed { get; }

    event Action? Disposing;
}
