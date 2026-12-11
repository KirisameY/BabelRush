using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.Test;

public class TypeDispatchTests
{
    private interface IRoot;

    private class Root : IRoot;

    private sealed class Leaf : Root;

    private sealed class OtherRoot : IRoot;

    private interface ILeft;

    private interface IRight;

    private sealed class Both : ILeft, IRight;

    private static TypeDispatch<object, string> NewDispatch()
    {
        var dispatch = new TypeDispatch<object, string>();
        dispatch.Register<IRoot>(_ => "root");
        dispatch.Register<Root>(_ => "root-class");
        return dispatch;
    }

    [Fact]
    public void Query_Before_Freeze_Throws()
    {
        var dispatch = new TypeDispatch<object, string>();
        dispatch.Register<IRoot>(_ => "root");

        Assert.Throws<InvalidOperationException>(() => dispatch.Create(new Root()));
    }

    [Fact]
    public void Register_After_Freeze_Throws()
    {
        var dispatch = NewDispatch();
        dispatch.Freeze();

        Assert.Throws<InvalidOperationException>(() => dispatch.Register<OtherRoot>(_ => "other"));
    }

    [Fact]
    public void Register_The_Same_Type_Twice_Throws()
    {
        var dispatch = new TypeDispatch<object, string>();
        dispatch.Register<IRoot>(_ => "root");

        Assert.Throws<InvalidOperationException>(() => dispatch.Register<IRoot>(_ => "again"));
    }

    [Fact]
    public void Freeze_Twice_Throws()
    {
        var dispatch = NewDispatch();
        dispatch.Freeze();

        Assert.Throws<InvalidOperationException>(dispatch.Freeze);
    }

    [Fact]
    public void Most_Specific_Registered_Type_Wins()
    {
        var dispatch = NewDispatch();
        dispatch.Freeze();

        // Root 比 IRoot 具体；Leaf 自己没有注册，落到 Root。
        Assert.Equal("root-class", dispatch.Create(new Leaf()));
        // OtherRoot 只满足 IRoot。
        Assert.Equal("root", dispatch.Create(new OtherRoot()));
    }

    [Fact]
    public void Order_Is_A_Linear_Extension_Of_Assignability()
    {
        var dispatch = new TypeDispatch<object, string>();
        dispatch.Register<IRoot>(_ => "root");
        dispatch.Register<ILeft>(_ => "left");
        dispatch.Register<IRight>(_ => "right");
        dispatch.Register<Root>(_ => "root-class");
        dispatch.Register<Leaf>(_ => "leaf");
        dispatch.Register<Both>(_ => "both");
        dispatch.Freeze();

        var order = dispatch.Order;
        for (var a = 0; a < order.Count; a++)
        for (var b = 0; b < order.Count; b++)
        {
            if (a == b || !order[b].IsAssignableFrom(order[a])) continue;
            // order[a] 比 order[b] 具体，必须排在后面。
            Assert.True(b < a, $"'{order[b]}' 必须排在 '{order[a]}' 之前。");
        }
    }

    [Fact]
    public void Incomparable_Registrations_Resolve_Deterministically()
    {
        var first = ResolveBoth();
        var second = ResolveBoth();

        // 两个不可比的注册同时命中：没有语义上的“更具体”，但取法必须稳定。
        Assert.Contains(first, new[] { "left", "right" });
        Assert.Equal(first, second);

        static string ResolveBoth()
        {
            var dispatch = new TypeDispatch<object, string>();
            dispatch.Register<ILeft>(_ => "left");
            dispatch.Register<IRight>(_ => "right");
            dispatch.Freeze();
            return dispatch.Create(new Both());
        }
    }

    [Fact]
    public void TryCreate_Distinguishes_No_Match_From_A_Null_Result()
    {
        var dispatch = new TypeDispatch<object, string>();
        dispatch.Register<IRoot>(_ => null);
        dispatch.Freeze();

        // 有规则但返回 null（例如“这个 VM 没有节点”）与完全没有规则不是一回事。
        Assert.True(dispatch.TryCreate(new Root(), out var nullResult));
        Assert.Null(nullResult);

        Assert.False(dispatch.TryCreate(new object(), out _));
    }
}
