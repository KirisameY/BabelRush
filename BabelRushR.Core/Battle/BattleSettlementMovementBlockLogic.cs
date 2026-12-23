using BabelRushR.Core.GamePlay;

using JetBrains.Annotations;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Battle;

[GamePlayAttachedLogic]
public sealed class BattleSettlementMovementBlockLogic : IGamePlayAttachedLogic
{
    public static readonly RegKey BlockReason = RegKey.From("core", "battle_settlement");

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
            // 仅订阅事件而不访问 gamePlay.BattleSettlement，保持弱表子系统按需懒创建。
            gamePlay.EventBus.Subscribe<BattleSettlementStartedEvent>(OnSettlementStarted);
            gamePlay.EventBus.Subscribe<BattleSettlementCompletedEvent>(OnSettlementCompleted);
        }

        public void Dispose()
        {
            _disposed = true;
            Release();
        }

        private void OnSettlementStarted(BattleSettlementStartedEvent e)
        {
            if (_disposed) return;
            // 结算已激活时若再次追加奖励仍会发 Started，复用既有凭据避免覆写泄漏计数。
            _block ??= _gamePlay.PlayerState.Movement.Block(BlockReason);
        }

        private void OnSettlementCompleted(BattleSettlementCompletedEvent e)
        {
            if (_disposed) return;
            Release();
        }

        private void Release() => Interlocked.Exchange(ref _block, null)?.Dispose();
    }
}
