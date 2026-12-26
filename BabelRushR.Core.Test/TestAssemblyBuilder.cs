using System.Reflection;
using System.Reflection.Emit;

using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

namespace BabelRushR.Core.Test;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OrderScanMarkerAttribute(string label) : Attribute
{
    public string Label { get; } = label;
}

/// <summary>在运行时造一个最小但真实可加载的程序集，供包加载相关的用例使用。</summary>
internal static class TestAssemblyBuilder
{
    public static byte[] BuildFixtureAssembly(string assemblyName)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);
        var type = module.DefineType($"{assemblyName}.Marker", TypeAttributes.Public | TypeAttributes.Class);
        type.DefineDefaultConstructor(MethodAttributes.Public);
        type.CreateType();

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    public static byte[] BuildDataRegisterInitializerAssembly(string assemblyName, string markerKey)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);
        var type = module.DefineType($"{assemblyName}.RegisterInitializer", TypeAttributes.Public | TypeAttributes.Class);

        var attributeCtor = typeof(DataRegisterInitializeAttribute).GetConstructor(Type.EmptyTypes)!;
        type.SetCustomAttribute(new CustomAttributeBuilder(attributeCtor, []));

        var getCurrentDomain = typeof(AppDomain).GetProperty(nameof(AppDomain.CurrentDomain))!.GetGetMethod()!;
        var setData = typeof(AppDomain).GetMethod(nameof(AppDomain.SetData), [typeof(string), typeof(object)])!;

        var cctor = type.DefineTypeInitializer();
        var il = cctor.GetILGenerator();
        il.Emit(OpCodes.Call, getCurrentDomain);
        il.Emit(OpCodes.Ldstr, markerKey);
        il.Emit(OpCodes.Ldstr, "initialized");
        il.Emit(OpCodes.Callvirt, setData);
        il.Emit(OpCodes.Ret);

        type.CreateType();

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    public static byte[] BuildOrderMarkerAssembly(string assemblyName, string label, string typeName = "Marker")
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);
        var type = module.DefineType($"{assemblyName}.{typeName}", TypeAttributes.Public | TypeAttributes.Class);

        var markerCtor = typeof(OrderScanMarkerAttribute).GetConstructor([typeof(string)])!;
        type.SetCustomAttribute(new CustomAttributeBuilder(markerCtor, [label]));
        // 显式引用 Core 类型，确保 Assembly.GetReferencedAssemblies() 包含 BabelRushR.Core。
        type.DefineField("_coreRef", typeof(AttributedTypeScanner), FieldAttributes.Private);
        type.DefineDefaultConstructor(MethodAttributes.Public);
        type.CreateType();

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }
}
