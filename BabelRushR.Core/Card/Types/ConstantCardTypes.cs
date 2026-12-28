using System.Collections.Immutable;

using BabelRushR.Core.EntityAction;
using BabelRushR.Core.EntityAction.Types;

using KirisameY.Registration.Data;
using KirisameY.Registration.Registering;


namespace BabelRushR.Core.Card.Types;

public static class ConstantCardTypes
{
    public static IRegistrant<ICardType> Registrant => new InnerRegistrant();


    // Types
    // ReSharper disable UnusedMember.Global

    public static readonly ICardType Strike = New("strike", 1, [
        new RecordTypedEntityActionExpression(ConstantEntityActionTypes.Attack, 6)
    ]);

    public static readonly ICardType Defense = New("defense", 1, []);

    // ReSharper restore UnusedMember.Global


    private static List<ICardType> CardTypes => field ??= [];

    private static ICardType New(string id, int cost, ImmutableArray<IEntityActionExpression> actions)
    {
        var type = new RecordCardType(RegKey.From("babelrush", id), cost, actions);
        CardTypes.Add(type);
        return type;
    }

    private class InnerRegistrant : IRegistrant<ICardType>
    {
        public void AcceptTarget(IRegisterTarget<ICardType> target) => CardTypes.ForEach(type => target.AddItem(type.ID, type));
    }
}