using BabelRushR.Core.Scenery;
using BabelRushR.Core.Scenery.Objects;
using BabelRushR.Mvvm.ViewModels;

namespace BabelRushR.Mvvm.Test;

public class SceneViewModelTests
{
    // 场景不再自带事件总线，本类只关心 Objects 的映射，不挂到 GamePlay 上也够用。
    private static CommonScene NewScene() => new();

    [Fact]
    public void Exposes_The_Source_Scene()
    {
        var scene = NewScene();

        var viewModel = new SceneViewModel(scene);

        Assert.Same(scene, viewModel.SourceScene);
    }

    [Fact]
    public void Objects_Map_Entities_To_Entity_ViewModels()
    {
        var scene = NewScene();
        var entity = new TestEntity(maxHP: 5);
        scene.AddObject(entity);

        var viewModel = new SceneViewModel(scene);

        var entityViewModel = Assert.IsType<EntityViewModel>(Assert.Single(viewModel.Objects));
        Assert.Same(entity, entityViewModel.SourceEntity);
    }

    [Fact]
    public void Objects_Without_A_Presenter_Use_The_Plain_ViewModel()
    {
        var scene = NewScene();
        var sceneObject = new TestSceneObject();
        scene.AddObject(sceneObject);

        var viewModel = new SceneViewModel(scene);

        var plainViewModel = Assert.IsType<PlainSceneObjectViewModel>(Assert.Single(viewModel.Objects));
        Assert.Same(sceneObject, plainViewModel.SourceObject);
    }

    [Fact]
    public void Objects_Are_Lazily_Created_And_Stable()
    {
        var viewModel = new SceneViewModel(NewScene());

        var objects = viewModel.Objects;

        Assert.Same(objects, viewModel.Objects);
    }

    private sealed class TestSceneObject : SceneObjectBase;
}
