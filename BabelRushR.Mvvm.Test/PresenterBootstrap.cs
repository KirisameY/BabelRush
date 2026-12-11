using System.Runtime.CompilerServices;

using BabelRushR.Mvvm.ViewModels;

namespace BabelRushR.Mvvm.Test;

internal static class PresenterBootstrap
{
    // 测试会直接用 SceneViewModel / GamePlayViewModel；分发表必须在第一次查询前冻结。
    [ModuleInitializer]
    internal static void Initialize() => SceneObjectViewModels.Initialize();
}
