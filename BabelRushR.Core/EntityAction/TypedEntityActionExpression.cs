using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.EntityAction;

public abstract record TypedEntityActionExpression(int Value = 0) : IEntityActionExpression
{
    protected abstract IEntityActionType ActionType { get; }

    public IEntityAction CreateAction() => ActionType.CreateAction(Value);
}

public sealed record RecordTypedEntityActionExpression(IEntityActionType Type, int Value = 0)
    : TypedEntityActionExpression(Value)
{
    protected override IEntityActionType ActionType => Type;
}

[TomlDerivedType<IEntityActionExpression>("core", "id")]
[TomlDerivedType<IEntityActionExpression>]
public sealed record DelayedRecordTypedEntityActionExpression(RegKey Id, int Value = 0)
    : TypedEntityActionExpression(Value)
{
    protected override IEntityActionType ActionType => EntityActionType.Registry[Id];

    public RecordTypedEntityActionExpression Resolve() => new(ActionType, Value);
}
