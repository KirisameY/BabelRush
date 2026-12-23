using System.Runtime.CompilerServices;

using BabelRushR.Core.Battle;
using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.Common;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Level;
using BabelRushR.Core.Scenery;

using KirisameY.EventBus;
using KirisameY.EventBus.Bus;

namespace BabelRushR.Core.GamePlay;

public class CommonGamePlay : ObservableObject, IGamePlay
{
    #region Construction & Lifetime

    private CommonGamePlay() { }

    public static CommonGamePlay Create(
        ulong seed,
        IEntity pcEntity,
        ILevelDefinition? level = null,
        int maxAP = 6,
        double apRegeneration = 1.0,
        double moveSpeed = PlayerMovement.DefaultSpeed)
    {
        var gamePlay = new CommonGamePlay
        {
            Randoms     = new GameRandoms(seed),
            Scene       = new CommonScene(),
            PlayerState = new CommonPlayerState(pcEntity, maxAP, apRegeneration, moveSpeed),
        };

        GamePlayAttachedLogicManager.RegisterDiscovered(gamePlay);
        gamePlay.SetLevel(level ?? PlaceHolderLevelDefinition.Instance);
        gamePlay.Scene.AddObject(pcEntity);
        gamePlay.Battle.TryJoinBattle(pcEntity, BattleSide.Ally);
        return gamePlay;
    }

    public static CommonGamePlay Create(ulong seed, GameStartInfo startInfo)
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

    private bool _disposed;
    public bool Disposed => _disposed;

    public event Action? Disposing;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true)) return;
        _deferredActions.Clear();
        _pendingFinish = null;
        Disposing?.Invoke();
    }

    #endregion


    #region Core State

    public IEventBus<GamePlayEvent> EventBus => field ??= new SimpleEventBus<GamePlayEvent>();

    public required GameRandoms Randoms { get; init; }

    public required IScene Scene
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            var old = field;
            if (old is not null) _level?.NotifyBeforeSceneReplaced(old);
            field = value;
            // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
            old?.Unattach();
            value.Attach(this);
            OnPropertyChanged();
            if (old is not null)
            {
                EventBus.Publish(new GamePlaySceneReplacedEvent(old, value));
                _level?.NotifyAfterSceneReplaced(value);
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

    private ILevel? _level;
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

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void InitializeEventHandlers() => GamePlayAttachedLogicManager.RegisterDiscovered(this);

    #endregion


    #region Update & Finish

    private const int MaxDeferredStepsPerFrame = 1024;
    private readonly Queue<Action> _deferredActions = [];
    private GamePlayOutcome? _pendingFinish;
    private bool _finishRaised;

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

    public event Action<GamePlayResult>? Finishing;

    public void Defer(Action action)
    {
        if (_disposed) return;
        _deferredActions.Enqueue(action);
    }

    public void RequestFinish(GamePlayOutcome outcome)
    {
        if (_disposed || _finishRaised || _pendingFinish.HasValue) return;
        _pendingFinish = outcome;
    }

    public void Update(double delta)
    {
        if (_disposed || !double.IsFinite(delta) || delta <= 0) return;

        DeltaTime =  delta;
        Time      += delta;

        PlayerState.Update(delta);
        Scene.Update(delta);
        DrainDeferredActions();
        RaisePendingFinish();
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

    private void RaisePendingFinish()
    {
        if (_disposed || _finishRaised || _pendingFinish is not { } outcome) return;

        _finishRaised  = true;
        _pendingFinish = null;
        Finishing?.Invoke(new GamePlayResult(outcome, Randoms.Seed, Time));
    }

    #endregion
}
