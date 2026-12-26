using JetBrains.Annotations;

namespace BabelRushR.Core.Data;

[AttributeUsage(AttributeTargets.Class, Inherited = false), MeansImplicitUse]
public sealed class CodeDataRegistrarAttribute : Attribute;

public interface ICodeDataRegistrar
{
    static abstract void Register(CodeRegistrationContext context);
}
