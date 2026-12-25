using System.ComponentModel;

using BabelRushR.Mvvm.Infrastructure;

namespace BabelRushR.Mvvm.ViewModels;

/// <summary>
///     顶层互斥页面的统一契约；使用接口以兼容 <see cref="ViewModelBase"/> 与 <see cref="ViewModelBase{TSelf}"/> 两条继承链。
/// </summary>
public interface IScreenViewModel : INotifyPropertyChanged, IDisposable;
