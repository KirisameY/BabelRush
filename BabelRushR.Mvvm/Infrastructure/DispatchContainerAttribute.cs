using JetBrains.Annotations;

namespace BabelRushR.Mvvm.Infrastructure;

/// <summary>
///     标记一个持有静态分发表的静态类；<see cref="DispatchManager.Initialize"/> 会发现并初始化它。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false), MeansImplicitUse]
public sealed class DispatchContainerAttribute : Attribute;
