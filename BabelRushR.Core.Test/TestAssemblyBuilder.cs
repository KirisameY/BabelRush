using System.Reflection;
using System.Reflection.Emit;

using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

namespace BabelRushR.Core.Test;

public static class CodeRegistrationTestHook
{
    private static readonly Dictionary<string, Action<CodeRegistrationContext>> Callbacks = [];

    public static void Register(string tag, Action<CodeRegistrationContext> callback) => Callbacks[tag] = callback;

    public static void Invoke(string tag, CodeRegistrationContext context)
    {
        if (Callbacks.TryGetValue(tag, out var callback)) callback(context);
    }

    public static void Clear() => Callbacks.Clear();
}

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

    public static byte[] BuildCodeDataRegistrarAssembly(string assemblyName, string tag, string typeName = "Registrar")
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);
        var type = module.DefineType(
            $"{assemblyName}.{typeName}",
            TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed);

        type.AddInterfaceImplementation(typeof(ICodeDataRegistrar));
        var attributeCtor = typeof(CodeDataRegistrarAttribute).GetConstructor(Type.EmptyTypes)!;
        type.SetCustomAttribute(new CustomAttributeBuilder(attributeCtor, []));

        var interfaceMethod = typeof(ICodeDataRegistrar).GetMethod(nameof(ICodeDataRegistrar.Register))!;
        var registerMethod = type.DefineMethod(
            nameof(ICodeDataRegistrar.Register),
            MethodAttributes.Public | MethodAttributes.Static,
            typeof(void),
            [typeof(CodeRegistrationContext)]);

        var invokeHook = typeof(CodeRegistrationTestHook).GetMethod(nameof(CodeRegistrationTestHook.Invoke))!;
        var il = registerMethod.GetILGenerator();
        il.Emit(OpCodes.Ldstr, tag);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, invokeHook);
        il.Emit(OpCodes.Ret);

        type.DefineMethodOverride(registerMethod, interfaceMethod);
        type.CreateType();

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    public static byte[] BuildInvalidCodeDataRegistrarAssembly(string assemblyName, InvalidRegistrarKind kind)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var module = builder.DefineDynamicModule(assemblyName);
        var attributes = TypeAttributes.Public | TypeAttributes.Class;
        if (kind is InvalidRegistrarKind.Abstract) attributes |= TypeAttributes.Abstract;

        var type = module.DefineType($"{assemblyName}.BadRegistrar", attributes);
        if (kind is InvalidRegistrarKind.OpenGeneric)
        {
            type.DefineGenericParameters("T");
        }

        var attributeCtor = typeof(CodeDataRegistrarAttribute).GetConstructor(Type.EmptyTypes)!;
        type.SetCustomAttribute(new CustomAttributeBuilder(attributeCtor, []));

        if (kind is InvalidRegistrarKind.Abstract or InvalidRegistrarKind.OpenGeneric)
        {
            type.AddInterfaceImplementation(typeof(ICodeDataRegistrar));
            var interfaceMethod = typeof(ICodeDataRegistrar).GetMethod(nameof(ICodeDataRegistrar.Register))!;
            var registerMethod = type.DefineMethod(
                nameof(ICodeDataRegistrar.Register),
                MethodAttributes.Public | MethodAttributes.Static,
                typeof(void),
                [typeof(CodeRegistrationContext)]);
            registerMethod.GetILGenerator().Emit(OpCodes.Ret);
            type.DefineMethodOverride(registerMethod, interfaceMethod);
        }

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

public enum InvalidRegistrarKind
{
    MissingInterface,
    Abstract,
    OpenGeneric
}
