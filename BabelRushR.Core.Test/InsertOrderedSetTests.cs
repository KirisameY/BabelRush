using BabelRushR.Core.Common.Collections;

namespace BabelRushR.Core.Test;

public class InsertOrderedSetTests
{
    [Fact]
    public void Add_Keeps_Insertion_Order_And_Rejects_Duplicates()
    {
        var set = new InsertOrderedSet<int>();

        Assert.True(set.Add(1));
        Assert.True(set.Add(2));
        Assert.False(set.Add(1));

        Assert.Equal(new[] { 1, 2 }, set.ToArray());
    }

    [Fact]
    public void CopyTo_Writes_Every_Element_At_Consecutive_Indexes()
    {
        var set = new InsertOrderedSet<int>();
        set.Add(1);
        set.Add(2);

        var array = new int[2];
        set.CopyTo(array, 0);

        Assert.Equal(new[] { 1, 2 }, array);
    }

    [Fact]
    public void Remove_Removes_Only_Existing_Elements()
    {
        var set = new InsertOrderedSet<int>();
        set.Add(1);
        set.Add(2);

        Assert.True(set.Remove(1));
        Assert.False(set.Remove(1));
        Assert.Equal(new[] { 2 }, set.ToArray());
    }
}
