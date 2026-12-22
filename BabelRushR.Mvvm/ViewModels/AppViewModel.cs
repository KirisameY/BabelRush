using System.Collections.Frozen;
using System.Collections.Immutable;

using BabelRushR.Core.App;
using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     应用根 VM：将 <see cref="IApp.CurrentState"/> 多态映射为顶层页面 VM，并转发退出请求。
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
            [nameof(IApp.CurrentState)] = ([SyncCurrentState], []),
        }.ToFrozenDictionary()
    );


    #region Construction & Lifetime

    public AppViewModel(IApp app) : base(app, Reactions)
    {
        _app             = app;
        _currentAppState = app.CurrentState;
        _currentScreen   = CreateScreen(_currentAppState);

        app.QuitRequested += OnQuitRequested;
        Track(new ActionDisposable(() => app.QuitRequested -= OnQuitRequested));
    }

    private readonly IApp _app;

    public IApp SourceApp => _app;

    protected override void DisposeCore()
    {
        var current = _currentScreen;
        _currentScreen   = null;
        _currentAppState = null;
        current?.Dispose();
    }

    #endregion


    #region Screen & Forwarding

    private IAppState? _currentAppState;

    private IScreenViewModel? _currentScreen;
    public IScreenViewModel? CurrentScreen => _currentScreen;

    public event Action? QuitRequested;

    public void Update(double delta)
    {
        if (IsDisposed) return;
        _app.Update(delta);
    }

    private void OnQuitRequested()
    {
        if (IsDisposed) return;
        QuitRequested?.Invoke();
    }

    private static IScreenViewModel? CreateScreen(IAppState? state) =>
        state is null ? null : AppStateViewModels.Dispatch.Create(state);

    private static void SyncCurrentState(AppViewModel instance)
    {
        var nextState = instance._app.CurrentState;
        if (ReferenceEquals(instance._currentAppState, nextState)) return;

        var nextScreen = CreateScreen(nextState);
        if (instance.IsDisposed)
        {
            nextScreen?.Dispose();
            return;
        }

        // 先同步通知视图层卸载解绑旧 UI，再释放旧页面 VM，最后才交回 Core 释放旧状态与旧 IGamePlay。
        var oldScreen = instance._currentScreen;
        instance._currentAppState = nextState;
        instance._currentScreen   = nextScreen;
        instance.OnPropertyChanged(nameof(CurrentScreen));
        oldScreen?.Dispose();
    }

    #endregion
}
