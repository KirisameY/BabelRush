using System;

using BabelRushR.Game.GUI.Entities;
using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

using Godot;

namespace BabelRushR.Game.GUI;

/// <summary>
///     VM 到节点原型的类型分发表：没有注册项意味着「这个 VM 不该有节点」，未匹配则为配置错误。
/// </summary>
public static class SceneObjectViews
{
    private static readonly TypeDispatch<SceneObjectViewModel, Node2D> Dispatch = new();

    public static bool IsFrozen => Dispatch.IsFrozen;

    public static void Register<T>(Func<T, Node2D?> factory) where T : SceneObjectViewModel
        => Dispatch.Register(factory);

    public static void Freeze() => Dispatch.Freeze();

    public static bool TryCreate(SceneObjectViewModel source, out Node2D? view)
        => Dispatch.TryCreate(source, out view);

    /// <summary>
    ///     注册内建的节点原型并冻结分发表；必须在第一次查询之前调用。
    /// </summary>
    public static void Initialize()
    {
        if (Dispatch.IsFrozen) return;

        Register<EntityViewModel>(viewModel =>
        {
            var ui = EntityUI.New();
            ui.ViewModel = viewModel;
            return ui;
        });
        Register<PlainSceneObjectViewModel>(_ => null);
        Freeze();
    }
}
