using BabelRushR.Core.Entity.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Entity;

public sealed record EntityTypeExpression(RegKey Id) : IEntityExpression
{
    public IEnumerable<EntityPlacement> CreateEntities() => [new(EntityType.Registry[Id].CreateEntity(), 0)];
}
