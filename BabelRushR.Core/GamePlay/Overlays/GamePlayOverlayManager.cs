using System.Runtime.CompilerServices;

using BabelRushR.Core.Common;

using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.GamePlay.Overlays;

public sealed class GamePlayOverlayManager : ObservableObject
{
    #region Construction & Lifetime

    private readonly IGamePlay _gamePlay;

    public GamePlayOverlayManager(IGamePlay gamePlay)
    {
        _gamePlay = gamePlay;
        _gamePlay.Disposing += OnGamePlayDisposing;
    }

    private void OnGamePlayDisposing()
    {
        if (_stack.Count == 0) return;

        var snapshot = _stack.ToArray();
        for (var i = snapshot.Length - 1; i >= 0; i--)
            snapshot[i].OnClosed(_gamePlay);

        _stack.Clear();
        OnPropertyChanged(nameof(CurrentOverlay));
        OnPropertyChanged(nameof(HasOverlay));
    }

    #endregion


    #region Overlays

    private readonly NotifiableList<IGamePlayOverlay> _stack = [];
    public IReadOnlyNotifiableList<IGamePlayOverlay> Stack => field ??= _stack.AsReadOnlyNotifiableList();

    public IGamePlayOverlay? CurrentOverlay => _stack.Count > 0 ? _stack[^1] : null;

    public bool HasOverlay => _stack.Count > 0;

    public bool Contains(IGamePlayOverlay overlay) => _stack.Contains(overlay);

    public bool TryOpen(IGamePlayOverlay overlay)
    {
        if (_gamePlay.Disposed || _stack.Contains(overlay)) return false;

        var wasEmpty = _stack.Count == 0;
        _stack.Add(overlay);
        overlay.OnOpened(_gamePlay);

        OnPropertyChanged(nameof(CurrentOverlay));
        if (wasEmpty) OnPropertyChanged(nameof(HasOverlay));
        _gamePlay.EventBus.Publish(new GamePlayOverlayOpenedEvent(overlay));
        return true;
    }

    public bool TryClose(IGamePlayOverlay overlay)
    {
        if (!_stack.Contains(overlay)) return false;

        // 先执行退出钩子再移出栈，并在移出前重查索引以防钩子内部重入 TryClose。
        overlay.OnClosed(_gamePlay);
        var index = _stack.IndexOf(overlay);
        if (index < 0) return true;

        var wasTop = index == _stack.Count - 1;
        _stack.RemoveAt(index);

        if (wasTop) OnPropertyChanged(nameof(CurrentOverlay));
        if (_stack.Count == 0) OnPropertyChanged(nameof(HasOverlay));
        _gamePlay.EventBus.Publish(new GamePlayOverlayClosedEvent(overlay));
        return true;
    }

    #endregion
}

public static class GamePlayOverlayAttachment
{
    private static readonly ConditionalWeakTable<IGamePlay, GamePlayOverlayManager> _cache = [];

    extension(IGamePlay gamePlay)
    {
        public GamePlayOverlayManager Overlays => _cache.GetOrAdd(gamePlay, static play => new(play));
    }
}
