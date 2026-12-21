using BabelRushR.Core.App;
using BabelRushR.Core.GamePlay;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Test;

public class AppTests
{
    private static GameStartInfo CreateInfo(string key) =>
        new(RegKey.From("test", key), RegKey.From("test", "hero"), RegKey.From("core", "404"), []);

    private static CommonGamePlay CreateGamePlay() =>
        CommonGamePlay.Create(1UL, new TestEntity(maxHP: 10));

    [Fact]
    public void Initial_State_Has_No_Active_GamePlay_And_Exposes_StartInfos()
    {
        var infos = new[] { CreateInfo("a"), CreateInfo("b") };
        using var app = new CommonApp(startInfosProvider: () => infos);

        Assert.Null(app.ActiveGamePlay);
        Assert.False(app.IsInGame);
        Assert.False(app.Disposed);
        Assert.Equal(infos, app.AvailableGameStartInfos);
    }

    [Fact]
    public void StartGamePlay_Passes_Arguments_Notifies_Properties_Before_Publishing_StartedEvent()
    {
        var info = CreateInfo("hero");
        var capturedArgs = new List<(ulong Seed, GameStartInfo Info)>();
        var trace = new List<string>();

        using var app = new CommonApp((seed, startInfo) =>
        {
            capturedArgs.Add((seed, startInfo));
            return CreateGamePlay();
        });

        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}:{app.IsInGame}");
        app.EventBus.Subscribe<AppGamePlayStartedEvent>(e =>
            trace.Add($"event:started:{ReferenceEquals(e.GamePlay, app.ActiveGamePlay)}"));

        var gamePlay = app.StartGamePlay(42UL, info);

        Assert.Same(gamePlay, app.ActiveGamePlay);
        Assert.True(app.IsInGame);
        Assert.Equal([(42UL, info)], capturedArgs);
        Assert.Equal(
            ["prop:ActiveGamePlay:True", "prop:IsInGame:True", "event:started:True"],
            trace);
    }

    [Fact]
    public void EndGamePlay_Notifies_Then_Publishes_EndedEvent_Then_Disposes_Old_GamePlay()
    {
        var trace = new List<string>();
        var created = CreateGamePlay();
        created.Disposing += () => trace.Add("gp:disposing");

        using var app = new CommonApp((_, _) => created);
        app.StartGamePlay(1UL, CreateInfo("hero"));

        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}:disposed={created.Disposed}");
        app.EventBus.Subscribe<AppGamePlayEndedEvent>(e =>
            trace.Add($"event:ended:same={ReferenceEquals(e.GamePlay, created)}:disposed={created.Disposed}"));

        app.EndGamePlay();

        Assert.Null(app.ActiveGamePlay);
        Assert.False(app.IsInGame);
        Assert.True(created.Disposed);
        Assert.Equal(
            [
                "prop:ActiveGamePlay:disposed=False",
                "prop:IsInGame:disposed=False",
                "event:ended:same=True:disposed=False",
                "gp:disposing",
            ],
            trace);

        // 无局时重复调用为无操作。
        trace.Clear();
        app.EndGamePlay();
        Assert.Empty(trace);
    }

    [Fact]
    public void StartGamePlay_While_In_Game_Replaces_And_Disposes_Old_GamePlay_In_Order()
    {
        var queue = new Queue<CommonGamePlay>([CreateGamePlay(), CreateGamePlay()]);
        var first = queue.Peek();
        var second = queue.ElementAt(1);
        var trace = new List<string>();

        first.Disposing += () => trace.Add("old:disposing");

        using var app = new CommonApp((_, _) => queue.Dequeue());
        app.StartGamePlay(1UL, CreateInfo("first"));

        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}");
        app.EventBus.Subscribe<AppGamePlayEndedEvent>(e =>
            trace.Add($"event:ended:old={ReferenceEquals(e.GamePlay, first)}:disposed={first.Disposed}"));
        app.EventBus.Subscribe<AppGamePlayStartedEvent>(e =>
            trace.Add($"event:started:new={ReferenceEquals(e.GamePlay, second)}"));

        var result = app.StartGamePlay(2UL, CreateInfo("second"));

        Assert.Same(second, result);
        Assert.Same(second, app.ActiveGamePlay);
        Assert.True(first.Disposed);
        Assert.False(second.Disposed);
        Assert.Equal(
            [
                "prop:ActiveGamePlay",
                "event:ended:old=True:disposed=False",
                "old:disposing",
                "event:started:new=True",
            ],
            trace);
    }

    [Fact]
    public void StartGamePlay_Factory_Failure_Preserves_Existing_Active_GamePlay()
    {
        var first = CreateGamePlay();
        var call = 0;

        using var app = new CommonApp((_, _) =>
            call++ == 0 ? first : throw new InvalidOperationException("boom"));
        app.StartGamePlay(1UL, CreateInfo("first"));

        Assert.Throws<InvalidOperationException>(() => app.StartGamePlay(2UL, CreateInfo("second")));
        Assert.Same(first, app.ActiveGamePlay);
        Assert.False(first.Disposed);
    }

    [Fact]
    public void Update_Forwards_Valid_Delta_And_Ignores_Invalid_Values()
    {
        var gamePlay = CreateGamePlay();
        using var app = new CommonApp((_, _) => gamePlay);

        app.Update(0.5); // 无局时不报错
        app.StartGamePlay(1UL, CreateInfo("hero"));

        app.Update(0);
        app.Update(-0.2);
        app.Update(double.NaN);
        app.Update(double.PositiveInfinity);
        Assert.Equal(0, gamePlay.Time, 10);

        app.Update(0.25);
        Assert.Equal(0.25, gamePlay.Time, 10);
        Assert.Equal(0.25, gamePlay.DeltaTime, 10);
    }

    [Fact]
    public void Dispose_Is_Idempotent_Ends_Active_GamePlay_Before_Disposing_Event_And_Blocks_New_Starts()
    {
        var trace = new List<string>();
        var gamePlay = CreateGamePlay();
        gamePlay.Disposing += () => trace.Add("gp:disposing");

        var app = new CommonApp((_, _) => gamePlay);
        app.StartGamePlay(1UL, CreateInfo("hero"));

        app.PropertyChanged += (_, e) => trace.Add($"prop:{e.PropertyName}");
        app.EventBus.Subscribe<AppGamePlayEndedEvent>(_ => trace.Add("event:ended"));
        app.Disposing += () => trace.Add("app:disposing");

        app.Dispose();
        app.Dispose();

        Assert.True(app.Disposed);
        Assert.Null(app.ActiveGamePlay);
        Assert.False(app.IsInGame);
        Assert.True(gamePlay.Disposed);
        Assert.Equal(
            [
                "prop:ActiveGamePlay",
                "prop:IsInGame",
                "event:ended",
                "gp:disposing",
                "app:disposing",
            ],
            trace);

        Assert.Throws<ObjectDisposedException>(() => app.StartGamePlay(2UL, CreateInfo("hero")));
        app.EndGamePlay();
        app.Update(0.5);
    }
}
