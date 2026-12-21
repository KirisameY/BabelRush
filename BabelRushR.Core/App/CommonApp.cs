using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;

using KirisameY.EventBus;
using KirisameY.EventBus.Bus;

namespace BabelRushR.Core.App;

public class CommonApp(
    Func<ulong, GameStartInfo, IGamePlay>? gamePlayFactory = null,
    Func<IEnumerable<GameStartInfo>>? startInfosProvider = null)
    : ObservableObject, IApp
{
    private readonly Func<ulong, GameStartInfo, IGamePlay> _gamePlayFactory = gamePlayFactory ?? CommonGamePlay.Create;
    private readonly Func<IEnumerable<GameStartInfo>> _startInfosProvider = startInfosProvider ?? (() => GameStartInfos.Registry.Values);

    private IGamePlay? _activeGamePlay;
    private bool _disposed;

    public IEventBus<AppEvent> EventBus => field ??= new SimpleEventBus<AppEvent>();

    public IGamePlay? ActiveGamePlay => _activeGamePlay;

    public bool IsInGame => _activeGamePlay is not null;

    public IEnumerable<GameStartInfo> AvailableGameStartInfos => _startInfosProvider();

    public bool Disposed => _disposed;

    public event Action? Disposing;

    public IGamePlay StartGamePlay(ulong seed, GameStartInfo startInfo)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // 先创建新局，避免工厂抛异常时破坏当前会话状态。
        var next = _gamePlayFactory(seed, startInfo);
        var old = _activeGamePlay;
        var wasInGame = old is not null;

        _activeGamePlay = next;
        OnPropertyChanged(nameof(ActiveGamePlay));
        if (!wasInGame) OnPropertyChanged(nameof(IsInGame));

        if (old is not null)
        {
            EventBus.Publish(new AppGamePlayEndedEvent(old));
            old.Dispose();
        }

        EventBus.Publish(new AppGamePlayStartedEvent(next));
        return next;
    }

    public void EndGamePlay()
    {
        if (_disposed || _activeGamePlay is not { } old) return;

        // 先落定状态并发布结束事件，最后才释放旧局，确保订阅者读取到的是未释放实例。
        _activeGamePlay = null;
        OnPropertyChanged(nameof(ActiveGamePlay));
        OnPropertyChanged(nameof(IsInGame));
        EventBus.Publish(new AppGamePlayEndedEvent(old));
        old.Dispose();
    }

    public void Update(double delta)
    {
        if (_disposed || !double.IsFinite(delta) || delta <= 0) return;
        _activeGamePlay?.Update(delta);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true)) return;

        if (_activeGamePlay is { } active)
        {
            _activeGamePlay = null;
            OnPropertyChanged(nameof(ActiveGamePlay));
            OnPropertyChanged(nameof(IsInGame));
            EventBus.Publish(new AppGamePlayEndedEvent(active));
            active.Dispose();
        }

        Disposing?.Invoke();
    }
}
