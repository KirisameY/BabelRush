using System.Collections.Immutable;

using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;

namespace BabelRushR.Core.Card.Types;

public record RecordCardType(RegKey ID, int Cost, ImmutableArray<(IEntityActionType Type, int Value)> Actions) : ICardType
{
    public ICard CreateCard() => new RecordTypedCard(this);
}

public record DelayedRecordCardType(RegKey ID, int Cost, ImmutableList<EntityActionEntry>? Actions) : ICardType
{
    public ImmutableList<EntityActionEntry> Actions { get; } = Actions ?? [];

    private RecordCardType FinalType => field ??= new(ID, Cost, [..Actions.Select(entry => (EntityActionType.Registry[entry.Type], entry.Value))]);
    public ICard CreateCard() => new RecordTypedCard(FinalType);
}