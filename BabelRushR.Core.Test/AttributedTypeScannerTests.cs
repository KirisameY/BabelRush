using System.Reflection;
using System.Runtime.Loader;

using BabelRushR.Core.Common;

namespace BabelRushR.Core.Test;

[Collection("Contents")]
public sealed class AttributedTypeScannerTests
{
    [Fact]
    public void AttributedTypeScanner_Orders_Core_Then_NonPack_Then_Packs_And_Skips_Stale_Pack_Contexts()
    {
        // 第一轮加载一个 stale 包；第二轮加载 early/late 两个包并验证 stale 被跳过。
        using (var staleEnv = new PackTestEnvironment())
        {
            staleEnv.AddDirectoryPack(new PackSpec("stale")
                                    .WithFile("$assemblies/Stale.dll",
                                              TestAssemblyBuilder.BuildOrderMarkerAssembly("Fixture.Scan.Stale", "stale")));
            staleEnv.Load();
        }

        using var env = new PackTestEnvironment();
        env.AddDirectoryPack(new PackSpec("pack_z")
                           .After("pack_a")
                           .WithFile("$assemblies/PackZ.dll",
                                     TestAssemblyBuilder.BuildOrderMarkerAssembly("Fixture.Scan.PackZ", "pack_z")));
        env.AddDirectoryPack(new PackSpec("pack_a")
                           .WithFile("$assemblies/PackA.dll",
                                     TestAssemblyBuilder.BuildOrderMarkerAssembly("Fixture.Scan.PackA", "pack_a")));

        env.Load();

        var labels = AttributedTypeScanner.FindTypesWithAttribute<OrderScanMarkerAttribute>()
                                          .Select(t => t.GetCustomAttribute<OrderScanMarkerAttribute>()!.Label)
                                          .ToList();

        Assert.Equal(["pack_a", "pack_z"], labels);

        // 显式传入包含 Core、非包与包程序集的列表时，严格按 Tier 0 < Tier 1 < Tier 2(包序) 排定。
        var packZAsm = FindPackAssembly("pack_z", "Fixture.Scan.PackZ");
        var packAAsm = FindPackAssembly("pack_a", "Fixture.Scan.PackA");
        var ordered = AttributedTypeScanner.OrderTypes([
            packZAsm.GetType("Fixture.Scan.PackZ.Marker")!,
            typeof(AttributedTypeScannerTests),
            typeof(AttributedTypeScanner),
            packAAsm.GetType("Fixture.Scan.PackA.Marker")!,
        ]);

        Assert.Equal([
            typeof(AttributedTypeScanner),
            typeof(AttributedTypeScannerTests),
            packAAsm.GetType("Fixture.Scan.PackA.Marker")!,
            packZAsm.GetType("Fixture.Scan.PackZ.Marker")!,
        ], ordered);
    }

    private static Assembly FindPackAssembly(string packId, string assemblyName)
    {
        var ctx = AssemblyLoadContext.All.Last(c => c.Name == $"PackAsmCtx({packId})");
        return Assert.Single(ctx.Assemblies, a => a.GetName().Name == assemblyName);
    }
}
