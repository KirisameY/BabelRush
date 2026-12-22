using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Core.Common;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class AppTests
{
    private static GameStartInfo CreateInfo(string key = "hero") =>
        new(RegKey.From("test", key), RegKey.From("test", "hero"), RegKey.From("core", "404"), []);

    private static CommonGamePlay CreateGamePlay(ulong seed = 1UL) =>
        CommonGamePlay.Create(seed, new TestEntity(maxHP: 10));

    private sealed class TraceState(string name, List<string> trace) : IAppState, IUpdatable, IDisposable
    {
        public string Name => name;

        public void OnEnter(IApp app) => trace.Add($"{name}:enter");

        public void OnExit(IApp app) => trace.Add($"{name}:exit");

        public void Update(double delta) => trace.Add($"{name}:update:{delta}");

        public void Dispose() => trace.Add($"{name}:dispose");
    }

    private sealed class PlainState : IAppState;

    [Fact]
    public void CommonApp_Enters_Initial_State_And_Transitions_In_Strict_Order()
    {
        var trace = new List<string>();
        var first = new TraceState("first", trace);
        var second = new TraceState("second", trace);

        using var app = new CommonApp(first);
        Assert.Same(first, app.CurrentState);
        Assert.Equal(["first:enter"], trace);
        trace.Clear();

        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}:{(app.CurrentState as TraceState)?.Name}");
        app.EventBus.Subscribe<AppStateChangedEvent>(e =>
            trace.Add($"event:{(e.OldState as TraceState)?.Name}->{(e.NewState as TraceState)?.Name}"));

        app.TransitionTo(second);

        Assert.Same(second, app.CurrentState);
        Assert.Equal(
            [
                "first:exit",
                "second:enter",
                "prop:CurrentState:second",
                "event:first->second",
                "first:dispose",
            ],
            trace);

        trace.Clear();
        app.TransitionTo(second);
        Assert.Empty(trace);
    }

    [Fact]
    public void CommonApp_Update_Forwards_Only_To_Updatable_And_Ignores_Invalid_Delta()
    {
        var trace = new List<string>();
        using var app = new CommonApp(new PlainState());

        app.Update(0.5);
        Assert.Empty(trace);

        app.TransitionTo(new TraceState("live", trace));
        trace.Clear();

        app.Update(0);
        app.Update(-0.2);
        app.Update(double.NaN);
        app.Update(double.PositiveInfinity);
        Assert.Empty(trace);

        app.Update(0.25);
        Assert.Equal(["live:update:0.25"], trace);
    }

    [Fact]
    public void CommonApp_RequestQuit_Raises_QuitRequested_And_Dispose_Is_Idempotent()
    {
        var trace = new List<string>();
        var state = new TraceState("active", trace);
        var app = new CommonApp(state);

        var quits = 0;
        app.QuitRequested += () => quits++;
        app.RequestQuit();
        Assert.Equal(1, quits);

        trace.Clear();
        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}");
        app.EventBus.Subscribe<AppStateChangedEvent>(e =>
            trace.Add($"event:{(e.OldState as TraceState)?.Name}->{(e.NewState is null ? "null" : "state")}"));
        app.Disposing += () => trace.Add("app:disposing");

        app.Dispose();
        app.Dispose();

        Assert.True(app.Disposed);
        Assert.Null(app.CurrentState);
        Assert.Equal(
            [
                "active:exit",
                "prop:CurrentState",
                "event:active->null",
                "active:dispose",
                "app:disposing",
            ],
            trace);

        Assert.Throws<ObjectDisposedException>(() => app.TransitionTo(new PlainState()));
        app.RequestQuit();
        app.Update(0.5);
        Assert.Equal(1, quits);
    }

    [Fact]
    public void Full_State_Flow_Transitions_From_Menu_To_Settlement_And_Restarts_Or_Returns()
    {
        var info = CreateInfo("mage");
        var startedSeeds = new List<ulong>();
        var seedQueue = new Queue<ulong>([100UL, 200UL]);
        var options = new GameFlowOptions(
            GamePlayFactory: (seed, _) =>
            {
                startedSeeds.Add(seed);
                return CreateGamePlay(seed);
            },
            StartInfosProvider: () => [info],
            RandomSeedFactory: () => seedQueue.Dequeue());

        var menu = new MainMenuAppState(options);
        using var app = new CommonApp(menu);

        var quits = 0;
        app.QuitRequested += () => quits++;
        menu.Quit();
        Assert.Equal(1, quits);

        menu.OpenCharacterSelect();
        var select = Assert.IsType<GameStartSelectionAppState>(app.CurrentState);
        Assert.Equal([info], select.AvailableStartInfos);
        // 已退出的旧状态忽略后续操作。
        menu.OpenCharacterSelect();
        Assert.Same(select, app.CurrentState);

        select.Back();
        var menuAgain = Assert.IsType<MainMenuAppState>(app.CurrentState);
        select.StartGame(999UL, info);
        Assert.Empty(startedSeeds);

        menuAgain.OpenCharacterSelect();
        select = Assert.IsType<GameStartSelectionAppState>(app.CurrentState);
        var gp1 = select.StartGame(42UL, info)!;
        var play1 = Assert.IsType<GamePlayAppState>(app.CurrentState);
        Assert.Same(gp1, play1.GamePlay);
        Assert.Same(info, play1.StartInfo);

        var trace = new List<string>();
        gp1.Disposing += () => trace.Add("gp1:disposing");
        app.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IApp.CurrentState))
                trace.Add($"prop:{app.CurrentState?.GetType().Name}:gp1Disposed={gp1.Disposed}");
        };
        app.EventBus.Subscribe<AppStateChangedEvent>(e =>
            trace.Add($"event:{e.NewState?.GetType().Name}:gp1Disposed={gp1.Disposed}"));

        gp1.PlayerState.PCEntity.Health.HP = 0;
        app.Update(0.5);

        var settlement = Assert.IsType<GamePlaySettlementAppState>(app.CurrentState);
        Assert.Same(info, settlement.StartInfo);
        Assert.Equal(new GamePlayResult(GamePlayOutcome.Defeat, 42UL, 0.5), settlement.Result);
        Assert.True(gp1.Disposed);
        Assert.Equal(
            [
                "prop:GamePlaySettlementAppState:gp1Disposed=False",
                "event:GamePlaySettlementAppState:gp1Disposed=False",
                "gp1:disposing",
            ],
            trace);

        var gp2 = settlement.Restart()!;
        var play2 = Assert.IsType<GamePlayAppState>(app.CurrentState);
        Assert.Same(gp2, play2.GamePlay);
        Assert.Equal(100UL, gp2.Randoms.Seed);
        // 已退出的结算状态忽略后续操作。
        settlement.ReturnToMenu();
        Assert.Same(play2, app.CurrentState);

        gp2.RequestFinish(GamePlayOutcome.Victory);
        app.Update(1.25);
        settlement = Assert.IsType<GamePlaySettlementAppState>(app.CurrentState);
        Assert.Equal(new GamePlayResult(GamePlayOutcome.Victory, 100UL, 1.25), settlement.Result);

        var gp3 = settlement.RestartSameSeed()!;
        var play3 = Assert.IsType<GamePlayAppState>(app.CurrentState);
        Assert.Same(gp3, play3.GamePlay);
        Assert.Equal(100UL, gp3.Randoms.Seed);

        gp3.RequestFinish(GamePlayOutcome.Defeat);
        app.Update(0.1);
        settlement = Assert.IsType<GamePlaySettlementAppState>(app.CurrentState);
        settlement.ReturnToMenu();
        Assert.IsType<MainMenuAppState>(app.CurrentState);
        Assert.Equal([42UL, 100UL, 100UL], startedSeeds);
    }

    [Fact]
    public void Start_And_Restart_Factory_Failure_Preserves_Current_State()
    {
        var info = CreateInfo();
        var shouldThrow = true;
        var options = new GameFlowOptions(
            GamePlayFactory: (seed, _) =>
                shouldThrow ? throw new InvalidOperationException("boom") : CreateGamePlay(seed),
            StartInfosProvider: () => [info],
            RandomSeedFactory: () => 5UL);

        var select = new GameStartSelectionAppState(options);
        using var app = new CommonApp(select);

        Assert.Throws<InvalidOperationException>(() => select.StartGame(1UL, info));
        Assert.Same(select, app.CurrentState);

        shouldThrow = false;
        var gp = select.StartGame(1UL, info)!;
        gp.RequestFinish(GamePlayOutcome.Victory);
        app.Update(0.2);

        var settlement = Assert.IsType<GamePlaySettlementAppState>(app.CurrentState);
        shouldThrow = true;

        Assert.Throws<InvalidOperationException>(() => settlement.Restart());
        Assert.Same(settlement, app.CurrentState);
        Assert.Throws<InvalidOperationException>(() => settlement.RestartSameSeed());
        Assert.Same(settlement, app.CurrentState);
    }
}
