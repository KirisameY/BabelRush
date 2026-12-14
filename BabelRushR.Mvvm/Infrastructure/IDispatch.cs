namespace BabelRushR.Mvvm.Infrastructure;

/// <summary>
///     可被 <see cref="DispatchManager"/> 统一冻结的分发表。
/// </summary>
public interface IDispatch
{
    bool IsFrozen { get; }

    void Freeze();
}
