using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.App.States;

public sealed class GamePlaySettlementAppState(GameStartInfo startInfo, GamePlayResult result) : IAppState
{
    private readonly GameStartInfo _startInfo = startInfo;
    private readonly GamePlayResult _result = result;
    private IApp? _app;

    public GameStartInfo StartInfo => _startInfo;

    public GamePlayResult Result => _result;

    void IAppState.OnEnter(IApp app) => _app = app;

    void IAppState.OnExit(IApp app)
    {
        if (ReferenceEquals(_app, app)) _app = null;
    }

    public void ReturnToMenu() => _app?.TransitionTo(new MainMenuAppState());

    public IGamePlay? Restart() => StartWithSeed(unchecked((ulong)Random.Shared.NextInt64()));

    public IGamePlay? RestartSameSeed() => StartWithSeed(_result.Seed);

    private IGamePlay? StartWithSeed(ulong seed)
    {
        if (_app is not { } app) return null;

        // 先创建新局再切换状态，避免创建异常时破坏当前结算状态。
        var gamePlay = CommonGamePlay.Create(seed, _startInfo);
        app.TransitionTo(new GamePlayAppState(gamePlay, _startInfo));
        return gamePlay;
    }
}
