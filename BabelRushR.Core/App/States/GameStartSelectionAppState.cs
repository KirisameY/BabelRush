using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.App.States;

public sealed class GameStartSelectionAppState(GameFlowOptions? options = null) : IAppState
{
    private readonly GameFlowOptions _options = options ?? GameFlowOptions.Default;
    private IApp? _app;

    public IEnumerable<GameStartInfo> AvailableStartInfos => _options.GetStartInfos();

    void IAppState.OnEnter(IApp app) => _app = app;

    void IAppState.OnExit(IApp app)
    {
        if (ReferenceEquals(_app, app)) _app = null;
    }

    public IEntityType ResolveEntityType(RegKey key) => _options.ResolveEntityType(key);

    public ulong NextRandomSeed() => _options.NextRandomSeed();

    public void Back() => _app?.TransitionTo(new MainMenuAppState(_options));

    public IGamePlay? StartGame(ulong seed, GameStartInfo startInfo)
    {
        if (_app is not { } app) return null;

        // 先创建新局再切换状态，避免工厂抛异常时破坏当前选角状态。
        var gamePlay = _options.CreateGamePlay(seed, startInfo);
        app.TransitionTo(new GamePlayAppState(gamePlay, startInfo, _options));
        return gamePlay;
    }
}
