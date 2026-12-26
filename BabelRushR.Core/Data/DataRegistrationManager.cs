using System.Reflection;
using System.Runtime.CompilerServices;

using BabelRushR.Core.Common;
using BabelRushR.Core.Contents;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;
using KirisameY.Relinq.Extensions;

using Zio;
using Zio.FileSystems;

namespace BabelRushR.Core.Data;

public static class DataRegistrationManager
{
    public static TRegistrant Attach<TRegistrant>(TRegistrant registrant)
        where TRegistrant : DataRegistrant
    {
        _dataRegistrants.Add(registrant);
        return registrant;
    }

    private static void InitializeRegisters()
    {
        AttributedTypeScanner.FindTypesWithAttribute<DataRegisterInitializeAttribute>()
                             .ForEach(type => RuntimeHelpers.RunClassConstructor(type.TypeHandle));
    }

    #region Code Registration

    private static readonly ConditionalWeakTable<object, object> _codeRegistrants = [];

    internal static void AttachCodeRegistrant<T>(IEnumerableRegistry<T> registry, CodeRegistrant<T> registrant) =>
        _codeRegistrants.AddOrUpdate(registry, registrant);

    internal static CodeRegistrant<T> GetCodeRegistrant<T>(IEnumerableRegistry<T> registry)
    {
        if (_codeRegistrants.TryGetValue(registry, out var raw) && raw is CodeRegistrant<T> registrant)
            return registrant;

        throw new InvalidOperationException($"Registry of '{typeof(T).Name}' does not support code registration.");
    }

    internal static void RunCodeRegistrars(IEnumerable<Assembly>? assemblies = null)
    {
        var registrarTypes = AttributedTypeScanner.FindTypesWithAttribute<CodeDataRegistrarAttribute>(assemblies);
        foreach (var type in registrarTypes)
        {
            AttributedTypeScanner.ValidateRegistrationType(type, typeof(ICodeDataRegistrar), "Code data registrar");
        }

        var context = new CodeRegistrationContext();
        try
        {
            foreach (var type in registrarTypes)
            {
                InvokeRegistrar(type, context);
            }
        }
        finally
        {
            context.Deactivate();
        }
    }

    private static void InvokeRegistrar(Type registrarType, CodeRegistrationContext context)
    {
        try
        {
            var method = typeof(DataRegistrationManager)
                        .GetMethod(nameof(InvokeRegistrarCore), BindingFlags.Static | BindingFlags.NonPublic)!
                        .MakeGenericMethod(registrarType);
            method.Invoke(null, [context]);
        }
        catch (TargetInvocationException ex)
        {
            throw new InvalidOperationException(
                $"Failed to run code data registrar '{registrarType.FullName}'.",
                ex.InnerException ?? ex);
        }
    }

    private static void InvokeRegistrarCore<T>(CodeRegistrationContext context) where T : ICodeDataRegistrar =>
        T.Register(context);

    #endregion


    private static readonly List<DataRegistrant> _dataRegistrants = [];

    private static readonly DoneEventSource _doneSource = new();
    public static IRegisterDoneEventSource DoneSource => _doneSource;

    private static event Action? RegisterDone;

    private class DoneEventSource : IRegisterDoneEventSource
    {
        event Action? IRegisterDoneEventSource.RegisterDone
        {
            add => RegisterDone += value;
            remove => RegisterDone -= value;
        }
    }

    [AutoContentsLoader("/data")]
    private class DataLoader : IContentsLoader<DataLoader>, IDisposable
    {
        public void Load(string packageName, FileSystemEntry entry)
        {
            if (entry is not DirectoryEntry directory) return;
            // 只是包内 /data 的视图：释放它不能把整包的文件系统一起释放，否则同一包里后续的加载器会拿到已释放的 FS。
            using var fs = new SubFileSystem(directory.FileSystem, directory.Path, false);
            _dataRegistrants.ForEach(reg => reg.Load(packageName, fs));
        }

        public static DataLoader Create()
        {
            InitializeRegisters();
            return new();
        }

        public void Dispose()
        {
            RegisterDone?.Invoke();
        }
    }
}