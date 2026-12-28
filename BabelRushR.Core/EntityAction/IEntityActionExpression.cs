using BabelRushR.Core.Common.Serializing;
using BabelRushR.Core.Entity.Actions;

namespace BabelRushR.Core.EntityAction;

[TomlPolymorphicType<DelayedRecordTypedEntityActionExpression>]
public interface IEntityActionExpression
{
    IEntityAction CreateAction();
}

public static class EntityActionExpressionExtensions
{
    extension(IEntityActionExpression expression)
    {
        public EntityPendingAction CreatePendingAction(double duration) =>
            EntityPendingAction.Create(expression, duration);
    }
}
