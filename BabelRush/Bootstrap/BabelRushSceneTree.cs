using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using BabelRushR.Core.Common;
using BabelRushR.Core.Contents;
using BabelRushR.Game.GUI.Bootstrap;
using BabelRushR.Mvvm.Infrastructure;

using Godot;

using Microsoft.Extensions.Logging;

using Zio;
using Zio.FileSystems;

using ZLogger;

namespace BabelRushR.Game.Bootstrap;

[GlobalClass]
public partial class BabelRushSceneTree : SceneTree
{
    private static readonly ILogger Logger = Logging.Logger<BabelRushSceneTree>();

    private Node? _stashedScene;
    private LoadingUI? _loadingUI;
    private Task? _bootstrapTask;
    private IReadOnlyList<string>? _latestProgress;
    private IReadOnlyList<string>? _displayedProgress;
    private bool _bootstrapHandled;

    public override void _Initialize()
    {
        // Godot 在 _Initialize 之前已完成启动场景实例化并挂到 Root，但尚未触发 EnterTree/Ready。
        if (CurrentScene is { } initial && Root is not null)
        {
            _stashedScene = initial;
            Root.RemoveChild(initial);
            CurrentScene = null;
        }

        if (Root is not null)
        {
            _loadingUI = LoadingUI.New();
            _loadingUI.QuitRequested += () => Quit(1);
            Root.AddChild(_loadingUI);
            CurrentScene = _loadingUI;
        }

        _bootstrapTask = LoadContentsAsync();
    }

    public override bool _Process(double delta)
    {
        if (!_bootstrapHandled && _bootstrapTask is { } task)
        {
            var latest = Volatile.Read(ref _latestProgress);
            if (!ReferenceEquals(latest, _displayedProgress) && latest is not null)
            {
                _displayedProgress = latest;
                _loadingUI?.SetProgress(latest);
            }

            if (task.IsCompleted)
            {
                _bootstrapHandled = true;
                HandleBootstrapCompleted(task);
            }
        }

        return base._Process(delta);
    }

    public override void _Finalize()
    {
        // 若用户在加载完成前关闭窗口，手动释放尚未挂回场景树的孤儿节点。
        if (_stashedScene is { } orphan)
        {
            _stashedScene = null;
            orphan.Free();
        }

        base._Finalize();
    }

    private Task LoadContentsAsync()
    {
        var contentsPath = ContentsInfo.GetContentsDirectoryPath();
        return Task.Run(async () =>
        {
            if (!Directory.Exists(contentsPath))
                throw new DirectoryNotFoundException($"Contents directory not found: {contentsPath}");

            using var fs = new PhysicalFileSystem();
            var contentsDir = new DirectoryEntry(fs, fs.ConvertPathFromInternal(contentsPath));
            var progress = new DirectProgress(stage => Volatile.Write(ref _latestProgress, stage));
            await ContentsLoaderManager.LoadPacksAsync(contentsDir, progress).ConfigureAwait(false);
        });
    }

    private void HandleBootstrapCompleted(Task task)
    {
        if (task.IsFaulted)
        {
            var ex = task.Exception?.GetBaseException();
            Logger.ZLogCritical(ex, $"Bootstrap failed: {ex?.Message}");
            GD.PushError($"Bootstrap failed: {ex}");
            _loadingUI?.ShowError(ex?.Message ?? "Unknown error");
            return;
        }

        // 在主线程冻结分发表，确保内容包 DLL 中的 [DispatchContainer] 已全部加载。
        DispatchManager.Initialize();

        if (_loadingUI is { } loading && Root is not null)
        {
            _loadingUI = null;
            Root.RemoveChild(loading);
            loading.QueueFree();
        }

        if (_stashedScene is { } stashed && Root is not null)
        {
            _stashedScene = null;
            Root.AddChild(stashed);
            CurrentScene = stashed;
        }
    }

    // 避免 System.Progress<T> 捕获空 SynchronizationContext 或额外排队，直接写入最新进度快照供主线程轮询。
    private sealed class DirectProgress(Action<IReadOnlyList<string>> report) : IProgress<IReadOnlyList<string>>
    {
        public void Report(IReadOnlyList<string> value) => report(value);
    }
}
