using BabelRushR.Core.GamePlay;

using JetBrains.Annotations;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Battle;

[GamePlayAttachedLogic]
public sealed class BattleMovementBlockLogic : IGamePlayAttachedLogic
{
    public static readonly RegKey BlockReason = RegKey.From("core", "battle");

    public static IDisposable Register(IGamePlay gamePlay) => new Handler(gamePlay);

    private sealed class Handler : IDisposable
    {
        private readonly IGamePlay _gamePlay;

        [HandlesResourceDisposal]
        private IDisposable? _block;

        private bool _disposed;

        public Handler(IGamePlay gamePlay)
        {
            _gamePlay = gamePlay;
            // 仅订阅事件而不访问 gamePlay.Battle，保持弱表子系统按需懒创建。
            gamePlay.EventBus.Subscribe<BattleStartedEvent>(OnBattleStarted);
            gamePlay.EventBus.Subscribe<BattleEndedEvent>(OnBattleEnded);
        }

        public void Dispose()
        {
            _disposed = true;
            Release();
        }

        private void OnBattleStarted(BattleStartedEvent e)
        {
            if (_disposed) return;
            _block ??= _gamePlay.PlayerState.Movement.Block(BlockReason);
        }

        private void OnBattleEnded(BattleEndedEvent e)
        {
            if (_disposed) return;
            Release();
        }

        private void Release() => Interlocked.Exchange(ref _block, null)?.Dispose();
    }
}
