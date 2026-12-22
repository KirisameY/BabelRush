namespace BabelRushR.Core.App.States;

public sealed class MainMenuAppState : IAppState
{
    private IApp? _app;

    void IAppState.OnEnter(IApp app) => _app = app;

    void IAppState.OnExit(IApp app)
    {
        if (ReferenceEquals(_app, app)) _app = null;
    }

    public void OpenCharacterSelect() => _app?.TransitionTo(new GameStartSelectionAppState());

    public void Quit() => _app?.RequestQuit();
}
