using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.App;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.Infrastructure;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     应用根 VM：管理顶层互斥页面切换，并将 <see cref="IApp.ActiveGamePlay"/> 同步到 <see cref="CurrentScreen"/>。
/// </summary>
/// <remarks>
///     本 VM 不拥有 <see cref="IApp"/>：<see cref="ViewModelBase.Dispose"/> 只释放自身订阅与当前页面 VM，
///     不释放 <see cref="IApp"/>。
/// </remarks>
public sealed class AppViewModel : ViewModelBase<AppViewModel>
{
    private static readonly PropertyChangeReactor<AppViewModel> Reactions = new(
        new Dictionary<string, (ImmutableArray<Action<AppViewModel>> Updates, ImmutableArray<string> Notifications)>
        {
            [nameof(IApp.ActiveGamePlay)] = ([SyncActiveGamePlay], []),
        }.ToFrozenDictionary()
    );

    private readonly IApp _app;
    private readonly Action? _onQuit;
    private readonly Func<RegKey, IEntityType>? _entityTypeResolver;
    private readonly Func<ulong>? _randomSeedFactory;
    private IScreenViewModel? _currentScreen;

    public AppViewModel(
        IApp app,
        Action? onQuit = null,
        Func<RegKey, IEntityType>? entityTypeResolver = null,
        Func<ulong>? randomSeedFactory = null)
        : base(app, Reactions)
    {
        _app                = app;
        _onQuit             = onQuit;
        _entityTypeResolver = entityTypeResolver;
        _randomSeedFactory  = randomSeedFactory;
        _currentScreen      = _app.ActiveGamePlay is { } active ? CreateGamePlay(active) : CreateMainMenu();
    }

    public IApp SourceApp => _app;

    public IScreenViewModel? CurrentScreen => _currentScreen;

    public void OpenMainMenu()
    {
        if (IsDisposed || _app.IsInGame) return;
        SwitchScreen(CreateMainMenu());
    }

    public void OpenCharacterSelect()
    {
        if (IsDisposed || _app.IsInGame) return;
        SwitchScreen(CreateCharacterSelect());
    }

    public void StartGamePlay(ulong seed, GameStartInfo startInfo)
    {
        if (IsDisposed) return;
        _app.StartGamePlay(seed, startInfo);
    }

    public void ReturnToMenu()
    {
        if (IsDisposed) return;
        _app.EndGamePlay();
    }

    public void RequestQuit()
    {
        if (IsDisposed) return;
        _onQuit?.Invoke();
    }

    public void Update(double delta)
    {
        if (IsDisposed) return;
        _app.Update(delta);
    }

    protected override void DisposeCore()
    {
        var current = _currentScreen;
        _currentScreen = null;
        current?.Dispose();
    }

    private MainMenuViewModel CreateMainMenu() =>
        new(onStartGame: OpenCharacterSelect, onQuit: RequestQuit);

    private GameStartSelectionViewModel CreateCharacterSelect() =>
        new(
            _app.AvailableGameStartInfos,
            _entityTypeResolver,
            _randomSeedFactory,
            onBack: OpenMainMenu,
            onStart: StartGamePlay);

    private GamePlayViewModel CreateGamePlay(IGamePlay gamePlay) =>
        new(gamePlay, onReturnToMenu: ReturnToMenu);

    private void SwitchScreen(IScreenViewModel next)
    {
        if (IsDisposed)
        {
            next.Dispose();
            return;
        }

        // 先同步通知视图层卸载解绑旧 UI，再释放旧页面 VM，最后才交回 Core 释放旧 IGamePlay。
        var old = _currentScreen;
        _currentScreen = next;
        OnPropertyChanged(nameof(CurrentScreen));
        old?.Dispose();
    }

    private static void SyncActiveGamePlay(AppViewModel instance)
    {
        if (instance._app.ActiveGamePlay is { } active)
        {
            if (instance._currentScreen is GamePlayViewModel current && ReferenceEquals(current.SourceGamePlay, active))
                return;

            instance.SwitchScreen(instance.CreateGamePlay(active));
            return;
        }

        // 仅在离开局内时自动切回主菜单，避免通配属性通知把停留在选角页的用户踢回主菜单。
        if (instance._currentScreen is GamePlayViewModel)
            instance.SwitchScreen(instance.CreateMainMenu());
    }
}
