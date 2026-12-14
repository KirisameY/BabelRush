using BabelRushR.Game.GUI.Entities;
using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

namespace BabelRushR.Game.GUI;

/// <summary>
///     场景物件的 VM 到节点原型的分发表。
/// </summary>
[DispatchContainer]
public static class SceneObjectViews
{
    public static TypeDispatch<SceneObjectViewModel, SceneObjectUI> Dispatch { get; } =
        DispatchManager.Create<SceneObjectViewModel, SceneObjectUI>(dispatch =>
        {
            dispatch.Register<EntityViewModel>(viewModel =>
            {
                var ui = EntityUI.New();
                ui.ViewModel = viewModel;
                return ui;
            });
            dispatch.Register<PlainSceneObjectViewModel>(_ => null);
        });
}
