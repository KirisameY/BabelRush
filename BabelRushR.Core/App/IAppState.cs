namespace BabelRushR.Core.App;

public interface IAppState
{
    protected internal void OnEnter(IApp app) { }

    protected internal void OnExit(IApp app) { }
}
