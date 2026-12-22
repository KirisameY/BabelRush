using System.ComponentModel;

using BabelRushR.Core.Common;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery;

using KirisameY.EventBus;

namespace BabelRushR.Core.GamePlay;

public interface IGamePlay : INotifyPropertyChanged, IUpdatable, IDisposable
{
    /// <summary>供逻辑层内部通信，表现层同步请订阅 Notify 相关接口。</summary>
    [Immutable] IEventBus<GamePlayEvent> EventBus { get; }

    [Immutable] GameRandoms Randoms { get; }

    IScene Scene { get; }
    ILevel Level { get; }

    [Immutable] IPlayerState PlayerState { get; }

    void SetLevel(ILevelDefinition level);

    void Defer(Action action);

    void RequestFinish(GamePlayOutcome outcome);

    event Action<GamePlayResult>? Finishing;

    /// <summary>开局以来经过的累计时间（秒）。</summary>
    double Time { get; }

    /// <summary>上一帧实际推进的时间（秒）。</summary>
    double DeltaTime { get; }

    bool Disposed { get; }
    event Action Disposing;
}