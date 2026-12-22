using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;

namespace BabelRushR.Core.App.States;

public sealed class GamePlayAppState(
    IGamePlay gamePlay,
    GameStartInfo startInfo,
    GameFlowOptions? options = null)
    : IAppState, IUpdatable, IDisposable
{
    private readonly IGamePlay _gamePlay = gamePlay;
    private readonly GameStartInfo _startInfo = startInfo;
    private readonly GameFlowOptions _options = options ?? GameFlowOptions.Default;
    private IApp? _app;

    public IGamePlay GamePlay => _gamePlay;

    public GameStartInfo StartInfo => _startInfo;

    void IAppState.OnEnter(IApp app)
    {
        _app                =  app;
        _gamePlay.Finishing += OnGamePlayFinishing;
    }

    void IAppState.OnExit(IApp app)
    {
        _gamePlay.Finishing -= OnGamePlayFinishing;
        if (ReferenceEquals(_app, app)) _app = null;
    }

    public void Update(double delta) => _gamePlay.Update(delta);

    public void Dispose()
    {
        _gamePlay.Finishing -= OnGamePlayFinishing;
        _gamePlay.Dispose();
    }

    private void OnGamePlayFinishing(GamePlayResult result) =>
        _app?.TransitionTo(new GamePlaySettlementAppState(_startInfo, result, _options));
}
