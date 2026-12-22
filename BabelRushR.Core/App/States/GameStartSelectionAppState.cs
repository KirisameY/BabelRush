using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.App.States;

public sealed class GameStartSelectionAppState : IAppState
{
    private IApp? _app;

    public IEnumerable<GameStartInfo> AvailableStartInfos => GameStartInfos.Registry.Values;

    void IAppState.OnEnter(IApp app) => _app = app;

    void IAppState.OnExit(IApp app)
    {
        if (ReferenceEquals(_app, app)) _app = null;
    }

    public void Back() => _app?.TransitionTo(new MainMenuAppState());

    public IGamePlay? StartGame(ulong seed, GameStartInfo startInfo)
    {
        if (_app is not { } app) return null;

        // 先创建新局再切换状态，避免创建异常时破坏当前选角状态。
        var gamePlay = CommonGamePlay.Create(seed, startInfo);
        app.TransitionTo(new GamePlayAppState(gamePlay, startInfo));
        return gamePlay;
    }
}
