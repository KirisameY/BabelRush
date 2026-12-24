using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.Card.Operations;
using BabelRushR.Core.GamePlay;
using BabelRushR.Core.GamePlay.Overlays;
using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     一局游戏的根 VM。视图只需要认识这一个对象。
/// </summary>
/// <remarks>
///     本 VM 不拥有 <see cref="IGamePlay"/>：<see cref="ViewModelBase.Dispose"/> 只撤销自身订阅，
///     不会释放游戏。游戏的创建者负责在适当时机调用 <see cref="IDisposable.Dispose"/>。
/// </remarks>
public sealed class GamePlayViewModel : ViewModelBase<GamePlayViewModel>, IScreenViewModel
{
    private static readonly PropertyChangeReactor<GamePlayViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<GamePlayViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(IGamePlay.Scene)]     = ([UpdateScene], [nameof(Scene)]),
            [nameof(IGamePlay.Time)]      = ([], [nameof(Time)]),
            [nameof(IGamePlay.DeltaTime)] = ([], [nameof(DeltaTime)]),
        }.ToFrozenDictionary()
    );

    private static readonly PropertyChangeReactor<GamePlayViewModel> PlayerEntityReactions = new(
        new Dictionary<string, (ImmutableArray<Action<GamePlayViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(ISceneObject.Position)] = ([], [nameof(PlayerPosition)]),
        }.ToFrozenDictionary()
    );

    private static readonly PropertyChangeReactor<GamePlayViewModel> OverlayReactions = new(
        new Dictionary<string, (ImmutableArray<Action<GamePlayViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(GamePlayOverlayManager.CurrentOverlay)] = ([SyncCurrentOverlay], []),
        }.ToFrozenDictionary()
    );


    #region Construction & Lifetime

    public GamePlayViewModel(IGamePlay gamePlay) : base(gamePlay, Reactions)
    {
        _gamePlay            = gamePlay;
        _currentOverlayModel = _gamePlay.Overlays.CurrentOverlay;
        _currentOverlay      = CreateOverlay(_currentOverlayModel);

        Track(_gamePlay.PlayerState.PCEntity.Subscribe(
            (_, args) => PlayerEntityReactions.Forward(args.PropertyName, this, OnPropertyChanged)));
        Track(_gamePlay.Overlays.Subscribe(
            (_, args) => OverlayReactions.Forward(args.PropertyName, this, OnPropertyChanged)));
    }

    protected override void DisposeCore()
    {
        var current = _currentOverlay;
        _currentOverlay      = null;
        _currentOverlayModel = null;
        current?.Dispose();
    }

    #endregion


    #region Core & Lifetime

    private readonly IGamePlay _gamePlay;

    public IGamePlay SourceGamePlay => _gamePlay;

    public double Time => _gamePlay.Time;

    public double DeltaTime => _gamePlay.DeltaTime;

    public double PlayerPosition => _gamePlay.PlayerState.PCEntity.Position;

    public void Update(double delta) => _gamePlay.Update(delta);

    public void Abandon()
    {
        if (IsDisposed) return;
        _gamePlay.RequestFinish(GamePlayOutcome.Defeat);
    }

    #endregion


    #region Sub ViewModels

    public SceneViewModel Scene
    {
        get => field ??= Track(new SceneViewModel(_gamePlay.Scene));
        private set
        {
            if (field == value) return;
            // ReSharper disable AssignNullToNotNullAttribute
            (var old, field) = (field, Track(value));
            // ReSharper restore AssignNullToNotNullAttribute
            if (old is null) return;
            Untrack(old);
            old.Dispose();
        }
    }

    public CardDeckViewModel CardDeck =>
        field ??= Track(new CardDeckViewModel(_gamePlay.PlayerState.CardDeck, _gamePlay.CardDirector));

    private IGamePlayOverlay? _currentOverlayModel;
    private IGamePlayOverlayViewModel? _currentOverlay;

    public IGamePlayOverlayViewModel? CurrentOverlay => _currentOverlay;

    private static IGamePlayOverlayViewModel? CreateOverlay(IGamePlayOverlay? overlay) =>
        overlay is null ? null : GamePlayOverlayViewModels.Dispatch.Create(overlay);

    private static void SyncCurrentOverlay(GamePlayViewModel instance)
    {
        var nextModel = instance._gamePlay.Overlays.CurrentOverlay;
        if (ReferenceEquals(instance._currentOverlayModel, nextModel)) return;

        var nextVm = CreateOverlay(nextModel);
        if (instance.IsDisposed)
        {
            nextVm?.Dispose();
            return;
        }

        // 先同步通知视图层卸载解绑旧叠加层，再释放旧叠加层 VM。
        var oldVm = instance._currentOverlay;
        instance._currentOverlayModel = nextModel;
        instance._currentOverlay      = nextVm;
        instance.OnPropertyChanged(nameof(CurrentOverlay));
        oldVm?.Dispose();
    }

    private static void UpdateScene(GamePlayViewModel instance)
    {
        if (ReferenceEquals(instance.Scene.SourceScene, instance._gamePlay.Scene)) return;
        instance.Scene = new SceneViewModel(instance._gamePlay.Scene);
    }

    #endregion
}
