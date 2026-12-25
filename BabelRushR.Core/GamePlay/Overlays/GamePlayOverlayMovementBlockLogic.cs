namespace BabelRushR.Core.GamePlay.Overlays;

[GamePlayAttachedLogic]
public sealed class GamePlayOverlayMovementBlockLogic : IGamePlayAttachedLogic
{
    public static IDisposable Register(IGamePlay gamePlay) => new Handler(gamePlay);

    private sealed class Handler : IDisposable
    {
        #region Construction & Lifetime

        private readonly IGamePlay _gamePlay;
        private bool _disposed;

        public Handler(IGamePlay gamePlay)
        {
            _gamePlay = gamePlay;
            // 仅订阅事件而不访问 gamePlay.Overlays，保持弱表子系统按需懒创建。
            gamePlay.EventBus.Subscribe<GamePlayOverlayOpenedEvent>(OnOverlayOpened);
            gamePlay.EventBus.Subscribe<GamePlayOverlayClosedEvent>(OnOverlayClosed);
        }

        public void Dispose()
        {
            _disposed = true;
            var snapshot = _blocks.Values.ToArray();
            _blocks.Clear();
            foreach (var handle in snapshot)
                handle.Dispose();
        }

        #endregion


        #region Event Handlers

        private readonly Dictionary<IGamePlayOverlay, IDisposable> _blocks = [];

        private void OnOverlayOpened(GamePlayOverlayOpenedEvent e)
        {
            if (_disposed || e.Overlay.MovementBlockReason is not { } reason) return;
            if (_blocks.ContainsKey(e.Overlay)) return;

            // ReSharper disable once NotDisposedResource
            _blocks[e.Overlay] = _gamePlay.PlayerState.Movement.Block(reason);
        }

        private void OnOverlayClosed(GamePlayOverlayClosedEvent e)
        {
            if (_disposed) return;
            if (_blocks.Remove(e.Overlay, out var handle))
                handle.Dispose();
        }

        #endregion
    }
}
