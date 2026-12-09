using KirisameY.NotifiableCollections.Collections;

namespace BabelRushR.Core.Common.Collections;

public class NotifiableInsertOrderedSet<T>(EqualityComparer<T>? comparer = null) : NotifiableSetSimpleBase<T>
{
    private readonly InsertOrderedSet<T> _set = new(comparer);

    protected override bool AddElement(T element) => _set.Add(element);

    protected override bool RemoveElement(T element) => _set.Remove(element);

    protected override void ClearElements() => _set.Clear();

    protected override IReadOnlySet<T> View => field ??= _set.AsReadOnly();
    protected override IEqualityComparer<T> EqualityComparer => field ??= comparer ?? EqualityComparer<T>.Default;
}