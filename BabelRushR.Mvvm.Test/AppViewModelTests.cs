using System.Reflection;

using BabelRushR.Core.App;
using BabelRushR.Core.App.States;
using BabelRushR.Core.Common;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.GamePlay;
using BabelRushR.Mvvm.ViewModels;

using KirisameY.Registration.Data;

namespace BabelRushR.Mvvm.Test;

public class AppViewModelTests
{
    private static readonly MethodInfo RaisePropertyChangedMethod =
        typeof(ObservableObject).GetMethod("OnPropertyChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void RaisePropertyChanged(IApp app, string? propertyName) =>
        RaisePropertyChangedMethod.Invoke(app, [propertyName]);

    private static GameStartInfo CreateInfo(string key = "hero") =>
        new(RegKey.From("pack", key), RegKey.From("pack", "hero"), RegKey.From("core", "404"), []);

    private static CommonGamePlay CreateGamePlay(ulong seed = 1UL) =>
        CommonGamePlay.Create(seed, new TestEntity(maxHP: 10));

    [Fact]
    public void Starts_With_Screen_Matching_Initial_App_State()
    {
        var info = CreateInfo();

        using var menuApp = new CommonApp(new MainMenuAppState());
        using var menuRoot = new AppViewModel(menuApp);
        Assert.IsType<MainMenuViewModel>(menuRoot.CurrentScreen);

        var gamePlay = CreateGamePlay();
        using var playApp = new CommonApp(new GamePlayAppState(gamePlay, info));
        using var playRoot = new AppViewModel(playApp);
        var playScreen = Assert.IsType<GamePlayViewModel>(playRoot.CurrentScreen);
        Assert.Same(gamePlay, playScreen.SourceGamePlay);

        var settlementState = new GamePlaySettlementAppState(info, new GamePlayResult(GamePlayOutcome.Victory, 9UL, 3.5));
        using var settlementApp = new CommonApp(settlementState);
        using var settlementRoot = new AppViewModel(settlementApp);
        var settlementScreen = Assert.IsType<GamePlaySettlementViewModel>(settlementRoot.CurrentScreen);
        Assert.Same(settlementState, settlementScreen.SourceState);
    }

    [Fact]
    public void Full_Navigation_Loop_Transitions_Through_Menu_Select_Play_And_Settlement()
    {
        var info = CreateInfo("mage");
        var started = new List<(ulong Seed, GameStartInfo Info)>();
        var options = new GameFlowOptions(
            GamePlayFactory: (seed, startInfo) =>
            {
                started.Add((seed, startInfo));
                return CreateGamePlay(seed);
            },
            StartInfosProvider: () => [info],
            EntityTypeResolver: key => new RecordEntityType(key, 20),
            RandomSeedFactory: () => 99UL);

        using var app = new CommonApp(new MainMenuAppState(options));
        using var root = new AppViewModel(app);

        var menu = Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
        menu.StartGame();
        var select = Assert.IsType<GameStartSelectionViewModel>(root.CurrentScreen);
        // 旧菜单 VM 已被释放，再调用回调不该触发切换。
        menu.StartGame();
        Assert.Same(select, root.CurrentScreen);

        select.SetSeedText("123");
        select.Start();
        var play = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        Assert.Equal([(123UL, info)], started);

        play.Abandon();
        Assert.Same(play, root.CurrentScreen);
        root.Update(0.5);

        var settlement = Assert.IsType<GamePlaySettlementViewModel>(root.CurrentScreen);
        Assert.Equal(GamePlayOutcome.Defeat, settlement.Outcome);
        Assert.Equal(123UL, settlement.Seed);
        Assert.Equal(0.5, settlement.ElapsedTime, 10);

        settlement.Restart();
        var restarted = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        Assert.Equal([(123UL, info), (99UL, info)], started);

        restarted.Abandon();
        root.Update(1.0);
        settlement = Assert.IsType<GamePlaySettlementViewModel>(root.CurrentScreen);
        settlement.RestartSameSeed();
        var sameSeed = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        Assert.Equal([(123UL, info), (99UL, info), (99UL, info)], started);

        sameSeed.Abandon();
        root.Update(0.25);
        settlement = Assert.IsType<GamePlaySettlementViewModel>(root.CurrentScreen);
        settlement.ReturnToMenu();
        Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
    }

    [Fact]
    public void Abandon_And_Update_Notifies_Settlement_Then_Disposes_ScreenVm_Then_Publishes_StateChanged_Then_Disposes_GamePlay()
    {
        var trace = new List<string>();
        var info = CreateInfo();
        var gamePlay = CreateGamePlay(7UL);
        gamePlay.Disposing += () => trace.Add("gp:disposing");

        var options = new GameFlowOptions(
            GamePlayFactory: (_, _) => gamePlay,
            StartInfosProvider: () => [info],
            EntityTypeResolver: key => new RecordEntityType(key, 20));

        using var app = new CommonApp(new GamePlayAppState(gamePlay, info, options));
        using var root = new AppViewModel(app);

        var gameScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        var playerVm = gameScreen.Scene.Find(gamePlay.PlayerState.PCEntity)!;
        var playerNotifications = NotificationRecorder.PropertyNames(playerVm);

        root.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(AppViewModel.CurrentScreen)) return;
            trace.Add($"prop:CurrentScreen:isSettlement={root.CurrentScreen is GamePlaySettlementViewModel}:gpDisposed={gamePlay.Disposed}");
        };
        app.EventBus.Subscribe<AppStateChangedEvent>(e =>
            trace.Add($"event:stateChanged:{e.NewState?.GetType().Name}:gpDisposed={gamePlay.Disposed}"));

        gameScreen.Abandon();
        root.Update(0.5);

        var oldSceneCount = gameScreen.Scene.Objects.Count;
        gamePlay.PlayerState.PCEntity.Health.HP = 0;

        Assert.Equal(0, oldSceneCount);
        Assert.Empty(playerNotifications);
        Assert.IsType<GamePlaySettlementViewModel>(root.CurrentScreen);
        Assert.True(gamePlay.Disposed);

        var notifyIdx = trace.IndexOf("prop:CurrentScreen:isSettlement=True:gpDisposed=False");
        var eventIdx = trace.IndexOf("event:stateChanged:GamePlaySettlementAppState:gpDisposed=False");
        var disposeIdx = trace.IndexOf("gp:disposing");
        Assert.True(notifyIdx >= 0 && eventIdx > notifyIdx && disposeIdx > eventIdx,
            $"Unexpected trace order: [{string.Join(", ", trace)}]");
    }

    [Fact]
    public void QuitRequested_Forwards_Until_Dispose_And_Wildcard_Notification_Does_Not_Rebuild_Screen()
    {
        var options = new GameFlowOptions(
            StartInfosProvider: () => [CreateInfo()],
            EntityTypeResolver: key => new RecordEntityType(key, 20));
        using var app = new CommonApp(new MainMenuAppState(options));
        using var root = new AppViewModel(app);

        var quits = 0;
        root.QuitRequested += () => quits++;

        var menu = Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
        menu.Quit();
        Assert.Equal(1, quits);

        RaisePropertyChanged(app, null);
        RaisePropertyChanged(app, nameof(IApp.CurrentState));
        Assert.Same(menu, root.CurrentScreen);

        root.Dispose();
        Assert.Null(root.CurrentScreen);
        Assert.False(app.Disposed);

        app.RequestQuit();
        Assert.Equal(1, quits);
    }

    [Fact]
    public void App_Dispose_Clears_CurrentScreen_To_Null()
    {
        var gamePlay = CreateGamePlay();
        var app = new CommonApp(new GamePlayAppState(gamePlay, CreateInfo()));
        using var root = new AppViewModel(app);

        var screen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        var sceneObjects = screen.Scene.Objects;
        app.Dispose();

        Assert.Null(root.CurrentScreen);
        Assert.Empty(sceneObjects);
        Assert.True(gamePlay.Disposed);
    }
}
