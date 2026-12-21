using System.Reflection;

using BabelRushR.Core.App;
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

    private static CommonGamePlay CreateGamePlay() =>
        CommonGamePlay.Create(1UL, new TestEntity(maxHP: 10));

    private static CommonApp CreateApp(
        Func<ulong, GameStartInfo, IGamePlay>? factory = null,
        IEnumerable<GameStartInfo>? startInfos = null) =>
        new(
            gamePlayFactory: factory ?? ((_, _) => CreateGamePlay()),
            startInfosProvider: () => startInfos ?? [CreateInfo()]);

    [Fact]
    public void Starts_On_MainMenu_When_No_Active_GamePlay_Or_On_GamePlay_When_Already_Active()
    {
        using var emptyApp = CreateApp();
        using var menuRoot = new AppViewModel(emptyApp);
        Assert.IsType<MainMenuViewModel>(menuRoot.CurrentScreen);

        using var activeApp = CreateApp();
        var gamePlay = activeApp.StartGamePlay(1UL, CreateInfo());
        using var gameRoot = new AppViewModel(activeApp);
        var screen = Assert.IsType<GamePlayViewModel>(gameRoot.CurrentScreen);
        Assert.Same(gamePlay, screen.SourceGamePlay);
        Assert.True(screen.CanReturnToMenu);
    }

    [Fact]
    public void Menu_And_CharacterSelect_Commands_Navigate_And_Dispose_Previous_Screens()
    {
        var quitCalled = 0;
        var started = new List<(ulong Seed, GameStartInfo Info)>();
        var info = CreateInfo("mage");

        using var app = CreateApp(
            factory: (seed, startInfo) =>
            {
                started.Add((seed, startInfo));
                return CreateGamePlay();
            },
            startInfos: [info]);
        using var root = new AppViewModel(
            app,
            onQuit: () => quitCalled++,
            entityTypeResolver: key => new RecordEntityType(key, 20),
            randomSeedFactory: () => 99UL);

        var menu = Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
        menu.Quit();
        Assert.Equal(1, quitCalled);

        menu.StartGame();
        var select = Assert.IsType<GameStartSelectionViewModel>(root.CurrentScreen);
        // 旧菜单 VM 已被释放，再调用回调不该触发二次切换。
        menu.StartGame();
        Assert.Same(select, root.CurrentScreen);

        select.Back();
        var menuAgain = Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
        Assert.NotSame(menu, menuAgain);
        // 旧选角 VM 已被释放，再调用回调不该触发开局。
        select.Start();
        Assert.Empty(started);
        Assert.False(app.IsInGame);

        menuAgain.StartGame();
        var selectAgain = Assert.IsType<GameStartSelectionViewModel>(root.CurrentScreen);
        selectAgain.SetSeedText("123");
        selectAgain.Start();

        var gameScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        Assert.Equal([(123UL, info)], started);
        Assert.True(gameScreen.CanReturnToMenu);
        Assert.Same(app.ActiveGamePlay, gameScreen.SourceGamePlay);
    }

    [Fact]
    public void ReturnToMenu_Notifies_CurrentScreen_Then_Disposes_ScreenVm_Then_Publishes_Ended_Then_Disposes_GamePlay()
    {
        var trace = new List<string>();
        var gamePlay = CreateGamePlay();
        gamePlay.Disposing += () => trace.Add("gp:disposing");

        using var app = CreateApp(factory: (_, _) => gamePlay);
        using var root = new AppViewModel(
            app,
            entityTypeResolver: key => new RecordEntityType(key, 20));

        root.StartGamePlay(1UL, CreateInfo());
        var gameScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        var playerVm = gameScreen.Scene.Find(gamePlay.PlayerState.PCEntity)!;
        var playerNotifications = NotificationRecorder.PropertyNames(playerVm);

        root.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(AppViewModel.CurrentScreen)) return;
            trace.Add($"prop:CurrentScreen:isMenu={root.CurrentScreen is MainMenuViewModel}:gpDisposed={gamePlay.Disposed}");
        };
        app.EventBus.Subscribe<AppGamePlayEndedEvent>(_ =>
            trace.Add($"event:ended:gpDisposed={gamePlay.Disposed}"));

        // 旧页面 VM 释放后，其内部 Scene/Entity 订阅必须已撤销。
        gameScreen.ReturnToMenu();
        var oldSceneCount = gameScreen.Scene.Objects.Count;
        gamePlay.PlayerState.PCEntity.Health.HP = 0;

        Assert.Equal(0, oldSceneCount);
        Assert.Empty(playerNotifications);
        Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
        Assert.False(app.IsInGame);
        Assert.True(gamePlay.Disposed);

        var notifyIdx = trace.IndexOf("prop:CurrentScreen:isMenu=True:gpDisposed=False");
        var eventIdx = trace.IndexOf("event:ended:gpDisposed=False");
        var disposeIdx = trace.IndexOf("gp:disposing");
        Assert.True(notifyIdx >= 0 && eventIdx > notifyIdx && disposeIdx > eventIdx,
            $"Unexpected trace order: [{string.Join(", ", trace)}]");
    }

    [Fact]
    public void Core_EndGamePlay_Returns_To_MainMenu_And_Replacing_GamePlay_Switches_Directly()
    {
        var queue = new Queue<CommonGamePlay>([CreateGamePlay(), CreateGamePlay()]);
        using var app = CreateApp(factory: (_, _) => queue.Dequeue());
        using var root = new AppViewModel(app);

        var seenScreens = new List<Type?>();
        root.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppViewModel.CurrentScreen))
                seenScreens.Add(root.CurrentScreen?.GetType());
        };

        var first = app.StartGamePlay(1UL, CreateInfo());
        var firstScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        var second = app.StartGamePlay(2UL, CreateInfo());
        var secondScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);

        Assert.NotSame(first, second);
        Assert.NotSame(firstScreen, secondScreen);
        Assert.Same(second, secondScreen.SourceGamePlay);
        Assert.Equal([typeof(GamePlayViewModel), typeof(GamePlayViewModel)], seenScreens);

        app.EndGamePlay();
        Assert.IsType<MainMenuViewModel>(root.CurrentScreen);
    }

    [Fact]
    public void Wildcard_App_Notification_Does_Not_Kick_CharacterSelect_Or_Rebuild_Same_GamePlay()
    {
        using var app = CreateApp();
        using var root = new AppViewModel(app, entityTypeResolver: key => new RecordEntityType(key, 20));

        root.OpenCharacterSelect();
        var select = Assert.IsType<GameStartSelectionViewModel>(root.CurrentScreen);
        RaisePropertyChanged(app, null);
        Assert.Same(select, root.CurrentScreen);

        root.StartGamePlay(1UL, CreateInfo());
        var gameScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        RaisePropertyChanged(app, nameof(IApp.ActiveGamePlay));
        RaisePropertyChanged(app, null);
        Assert.Same(gameScreen, root.CurrentScreen);
    }

    [Fact]
    public void Update_Forwards_To_App_And_Dispose_Does_Not_Dispose_App()
    {
        var gamePlay = CreateGamePlay();
        using var app = CreateApp(factory: (_, _) => gamePlay);
        var root = new AppViewModel(app);

        root.StartGamePlay(1UL, CreateInfo());
        var gameScreen = Assert.IsType<GamePlayViewModel>(root.CurrentScreen);
        root.Update(0.5);
        Assert.Equal(0.5, gamePlay.Time, 10);

        root.Dispose();
        Assert.Null(root.CurrentScreen);
        Assert.False(app.Disposed);
        Assert.False(gamePlay.Disposed);

        root.Update(0.5);
        Assert.Equal(0.5, gamePlay.Time, 10);

        // 释放后不再响应外部切换，且旧页面 VM 已释放。
        gameScreen.ReturnToMenu();
        Assert.True(app.IsInGame);

        app.EndGamePlay();
        Assert.Null(root.CurrentScreen);
    }
}
