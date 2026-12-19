using BabelRushR.Core.Card;
using BabelRushR.Core.Entity;
using BabelRushR.Core.Entity.Types;
using BabelRushR.Core.Level;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.GamePlay;

public sealed class PlaceHolderGameStartInfo : IGameStartInfo
{
    private PlaceHolderGameStartInfo() { }

    public static PlaceHolderGameStartInfo Instance => field ??= new();

    public RegKey ID => field ??= RegKey.From("core", "404");

    public IEntity CreatePlayerEntity() => PlaceHolderEntityType.Instance.CreateEntity();

    public IEnumerable<ICard> CreateStartingCards() => [];

    public ILevelDefinition GetInitialLevel() => PlaceHolderLevelDefinition.Instance;
}
