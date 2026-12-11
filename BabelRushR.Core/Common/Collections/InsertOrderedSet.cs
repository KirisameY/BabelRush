using System.Collections;
using System.Diagnostics.CodeAnalysis;

using KirisameY.GenericUtils;
using KirisameY.Relinq.Extensions;

namespace BabelRushR.Core.Common.Collections;

public class InsertOrderedSet<T> : ISet<T>
{
    private readonly EqualityComparer<T> _comparer;
    private readonly Dictionary<Optional<T>, LinkedListNode<T>> _dictionary;
    private readonly LinkedList<T> _linkedList = [];
    private readonly Lock _lock = new();

    public InsertOrderedSet(EqualityComparer<T>? comparer = null)
    {
        _comparer = comparer ?? EqualityComparer<T>.Default;
        _dictionary = new(EqualityComparer<Optional<T>>.Create(
            (x, y) => (x, y) switch
            {
                ({ HasValue: false }, { HasValue: false })                             => true,
                ({ HasValue: true, Value: var vx }, { HasValue: true, Value: var vy }) => _comparer.Equals(vx, vy),
                (_, _)                                                                 => false
            },
            // 与上面的相等规则保持一致：无值统一用 0，有值用元素自己的杂凑。
            optional => optional.HasValue ? _comparer.GetHashCode(optional.Value!) : 0
        ));
    }

    public IEnumerator<T> GetEnumerator() => _linkedList.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();


    public void ExceptWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            other.ForEach(e => RemoveCore(e));
        }
    }

    public void IntersectWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            var s = _dictionary.Keys.Select(s => s.HasValue ? s.Value : default!).ToHashSet();
            other.ForEach(e => s.Remove(e));
            ExceptWith(s);
        }
    }

    private readonly HashSet<T> _found = [];

    public bool IsProperSubsetOf(IEnumerable<T> other)
    {
        uint sum = 0;
        lock (_lock)
        {
            _found.Clear();
            foreach (var e in other.Distinct(_comparer))
            {
                if (_dictionary.ContainsKey(Optional.FromNullable(e))) _found.Add(e);
                sum++;
            }
            if (_found.Count < _dictionary.Count) return false;
            if (sum == _dictionary.Count) return false;
        }
        return true;
    }

    public bool IsProperSupersetOf(IEnumerable<T> other)
    {
        uint sum = 0;
        lock (_lock)
        {
            foreach (var e in other.Distinct(_comparer))
            {
                if (!_dictionary.ContainsKey(Optional.FromNullable(e))) return false;
                sum++;
            }
            if (sum == _dictionary.Count) return false;
        }
        return true;
    }

    public bool IsSubsetOf(IEnumerable<T> other)
    {
        lock (_lock)
        {
            _found.Clear();
            foreach (var e in other.Distinct(_comparer))
            {
                if (_dictionary.ContainsKey(Optional.FromNullable(e))) _found.Add(e);
            }
            if (_found.Count < _dictionary.Count) return false;
        }
        return true;
    }

    public bool IsSupersetOf(IEnumerable<T> other)
    {
        lock (_lock)
        {
            foreach (var e in other.Distinct(_comparer))
            {
                if (!_dictionary.ContainsKey(Optional.FromNullable(e))) return false;
            }
        }
        return true;
    }

    public bool Overlaps(IEnumerable<T> other)
    {
        lock (_lock)
        {
            foreach (var e in other)
            {
                if (_dictionary.ContainsKey(Optional.FromNullable(e))) return true;
            }
        }
        return false;
    }

    public bool SetEquals(IEnumerable<T> other)
    {
        uint sum = 0;
        lock (_lock)
        {
            foreach (var e in other.Distinct(_comparer))
            {
                if (!_dictionary.ContainsKey(Optional.FromNullable(e))) return false;
                sum++;
            }
            if (sum != _dictionary.Count) return false;
        }
        return true;
    }

    public void SymmetricExceptWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            foreach (var e in other.Distinct(_comparer))
            {
                if (!AddCore(e)) RemoveCore(e);
            }
        }
    }

    public void UnionWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            foreach (var e in other)
            {
                AddCore(e);
            }
        }
    }

    public bool Add(T item)
    {
        lock (_lock)
        {
            return AddCore(item);
        }
    }

    void ICollection<T>.Add(T item) => Add(item);

    [SuppressMessage("ReSharper", "InconsistentlySynchronizedField")]
    private bool AddCore(T item)
    {
        var opt = Optional.FromNullable(item);
        if (_dictionary.ContainsKey(opt)) return false;
        var n = _linkedList.AddLast(item);
        _dictionary.Add(opt, n);
        return true;
    }

    public void Clear()
    {
        lock (_lock)
        {
            _dictionary.Clear();
            _linkedList.Clear();
        }
    }

    public bool Contains(T item)
    {
        // ReSharper disable once InconsistentlySynchronizedField
        return _dictionary.ContainsKey(Optional.FromNullable(item));
    }

    public void CopyTo(T[] array, int arrayIndex)
    {
        var i = arrayIndex;
        lock (_lock)
        {
            foreach (var item in _linkedList)
            {
                array[i++] = item;
            }
        }
    }

    public bool Remove(T item)
    {
        lock (_lock)
        {
            return RemoveCore(item);
        }
    }

    [SuppressMessage("ReSharper", "InconsistentlySynchronizedField")]
    private bool RemoveCore(T item)
    {
        if (!_dictionary.Remove(Optional.FromNullable(item), out var n)) return false;
        _linkedList.Remove(n);
        return true;
    }

    // ReSharper disable once InconsistentlySynchronizedField
    public int Count => _dictionary.Count;
    public bool IsReadOnly => false;
}