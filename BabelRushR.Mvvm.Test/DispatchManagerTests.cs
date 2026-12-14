using BabelRushR.Mvvm.Infrastructure;
using BabelRushR.Mvvm.ViewModels;

namespace BabelRushR.Mvvm.Test;

public class DispatchManagerTests
{
    [Fact]
    public void Initialize_Discovers_And_Freezes_Containers()
    {
        Assert.True(SceneObjectViewModels.Dispatch.IsFrozen);
    }

    [Fact]
    public void Initialize_Twice_Throws()
    {
        Assert.Throws<InvalidOperationException>(DispatchManager.Initialize);
    }

    [Fact]
    public void Create_After_Initialize_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
        {
            DispatchManager.Create<object, string>();
        });
    }
}
