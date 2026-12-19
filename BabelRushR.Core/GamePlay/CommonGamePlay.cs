using System.Runtime.CompilerServices;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;

using KirisameY.EventBus;
using KirisameY.EventBus.Bus;

namespace BabelRushR.Core.GamePlay;

/// <summary>
///     <see cref="IGamePlay"/> 的默认实现。
/// </summary>
public class CommonGamePlay : ObservableObject, IGamePlay
{
    private CommonGamePlay() { }

    /// <summary>
    /// 自建事件总线、场景、关卡与玩家状态，放入玩家实体，并注册自动发现的事件处理器。
    /// </summary>
    public static CommonGamePlay Create(ulong seed, IEntity pcEntity, ILevelDefinition? level = null, int maxAP = 6, double apRegeneration = 1.0)
    {
        var gamePlay = new CommonGamePlay
        {
            Randoms     = new GameRandoms(seed),
            Scene       = new CommonScene(),
            PlayerState = new CommonPlayerState(pcEntity, maxAP, apRegeneration),
        };

        GamePlayAttachedLogicManager.RegisterDiscovered(gamePlay);
        gamePlay.SetLevel(level ?? PlaceHolderLevelDefinition.Instance);
        gamePlay.Scene.AddObject(pcEntity);
        gamePlay.Battle.TryJoinBattle(pcEntity, BattleSide.Ally);
        return gamePlay;
    }

    public static CommonGamePlay Create(ulong seed, IGameStartInfo startInfo)
    {
        var pcEntity = startInfo.CreatePlayerEntity();
        var gamePlay = new CommonGamePlay
        {
            Randoms     = new GameRandoms(seed),
            Scene       = new CommonScene(),
            PlayerState = new CommonPlayerState(pcEntity),
        };

        GamePlayAttachedLogicManager.RegisterDiscovered(gamePlay);
        gamePlay.SetLevel(startInfo.GetInitialLevel());
        gamePlay.Scene.AddObject(pcEntity);
        gamePlay.Battle.TryJoinBattle(pcEntity, BattleSide.Ally);

        foreach (var card in startInfo.CreateStartingCards())
            gamePlay.PlayerState.CardDeck.AddCard(card, CardPile.Draw);

        return gamePlay;
    }

    private const int MaxDeferredStepsPerFrame = 1024;
    private readonly Queue<Action> _deferredActions = [];
    private ILevel? _level;

    public IEventBus<GamePlayEvent> EventBus => field ??= new SimpleEventBus<GamePlayEvent>();

    public required GameRandoms Randoms { get; init; }

    public required IScene Scene
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            var old = field;
            if (old is not null) _level?.OnBeforeSceneReplaced(old);
            field = value;
            // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
            old?.Unattach();
            value.Attach(this);
            OnPropertyChanged();
            if (old is not null)
            {
                EventBus.Publish(new GamePlaySceneReplacedEvent(old, value));
                _level?.OnAfterSceneReplaced(value);
            }
        }
    }

    public required IPlayerState PlayerState
    {
        get;
        init
        {
            field = value;
            value.Initialize(this);
        }
    }

    public ILevel Level
    {
        get => _level ?? (Level = new CommonLevel());
        private set
        {
            var old = _level;
            if (!SetProperty(ref _level, value)) return;

            old?.Unattach();
            value.Attach(this);
        }
    }

    public void SetLevel(ILevelDefinition levelDefinition) => Level = levelDefinition.GenerateLevel(this);

    public void Defer(Action action)
    {
        if (_disposed) return;
        _deferredActions.Enqueue(action);
    }

    internal void OnSceneObjectAdded(ISceneObject obj) => _level?.OnSceneObjectAdded(obj);
    void IGamePlay.OnSceneObjectAdded(ISceneObject obj) => OnSceneObjectAdded(obj);

    internal void OnBeforeSceneObjectsRemoved(IReadOnlyList<ISceneObject> objects) => _level?.OnBeforeSceneObjectsRemoved(objects);
    void IGamePlay.OnBeforeSceneObjectsRemoved(IReadOnlyList<ISceneObject> objects) => OnBeforeSceneObjectsRemoved(objects);


    public double Time
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public double DeltaTime
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public void Update(double delta)
    {
        if (_disposed || !double.IsFinite(delta) || delta <= 0) return;

        DeltaTime =  delta;
        Time      += delta;

        PlayerState.Update(delta);
        Scene.Update(delta);
        DrainDeferredActions();
    }

    private void DrainDeferredActions()
    {
        var steps = 0;
        while (!_disposed && _deferredActions.TryDequeue(out var action))
        {
            if (++steps > MaxDeferredStepsPerFrame)
            {
                _deferredActions.Clear();
                throw new InvalidOperationException(
                    $"Deferred action queue exceeded {MaxDeferredStepsPerFrame} steps in a single frame.");
            }
            action();
        }

        if (_disposed) _deferredActions.Clear();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void InitializeEventHandlers() => GamePlayAttachedLogicManager.RegisterDiscovered(this);

    private bool _disposed;
    public bool Disposed => _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true)) return;
        _deferredActions.Clear();
        Disposing?.Invoke();
    }

    public event Action? Disposing;
}