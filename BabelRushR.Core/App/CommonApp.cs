using BabelRushR.Core.Common;

using KirisameY.EventBus;
using KirisameY.EventBus.Bus;

namespace BabelRushR.Core.App;

public class CommonApp : ObservableObject, IApp
{
    #region Construction & Lifetime

    public CommonApp(IAppState initialState)
    {
        _currentState = initialState;
        initialState.OnEnter(this);
    }

    private bool _disposed;
    public bool Disposed => _disposed;

    public event Action? Disposing;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true)) return;

        if (_currentState is { } old)
        {
            old.OnExit(this);
            _currentState = null;
            OnPropertyChanged(nameof(CurrentState));
            EventBus.Publish(new AppStateChangedEvent(old, null));
            (old as IDisposable)?.Dispose();
        }

        Disposing?.Invoke();
    }

    #endregion


    #region State & Control

    public IEventBus<AppEvent> EventBus => field ??= new SimpleEventBus<AppEvent>();

    private IAppState? _currentState;
    public IAppState? CurrentState => _currentState;

    public event Action? QuitRequested;

    public void TransitionTo(IAppState next)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_currentState, next)) return;

        var old = _currentState;
        old?.OnExit(this);
        _currentState = next;
        next.OnEnter(this);

        // 先通知并发布状态切换事件，最后再释放旧状态，确保订阅者在卸载解绑时读取到的旧资源仍未释放。
        OnPropertyChanged(nameof(CurrentState));
        EventBus.Publish(new AppStateChangedEvent(old, next));
        (old as IDisposable)?.Dispose();
    }

    public void Update(double delta)
    {
        if (_disposed || !double.IsFinite(delta) || delta <= 0) return;
        if (_currentState is IUpdatable updatable) updatable.Update(delta);
    }

    public void RequestQuit()
    {
        if (_disposed) return;
        QuitRequested?.Invoke();
    }

    #endregion
}
