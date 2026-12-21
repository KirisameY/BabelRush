using System;
using System.Linq;
using System.Threading;

using KirisameY.BindingBridge;
using KirisameY.BindingBridge.Binder;
using KirisameY.GenericUtils;
using KirisameY.NotifiableCollections.Collections;
using KirisameY.NotifiableCollections.EventArgs;

namespace BabelRushR.Game.Binding;

public static class CollectionBindingExtensions
{
    extension(IDataBinder binder)
    {
        // KirisameY.BindingBridge 0.1.10 的 BindCollection 仅支持同元素类型绑定；
        // 这里维护一份转换后的可通知列表再交给 binder.BindCollection，使已注册的目标解析器（如 Container）负责节点生命周期。
        public IBindHandle BindCollection<TSourceItem, TTargetItem, TTarget>(
            IReadOnlyNotifiableList<TSourceItem> source,
            TTarget target,
            Func<TSourceItem, TTargetItem> converter)
            where TTarget : class
        {
            var converted = source.Select(converter).ToNotifiableList();
            var inner = binder.BindCollection(converted.AsReadOnlyNotifiableList(), target, TypeA.Of<TTargetItem>());

            source.ListUpdated += Handler;
            return new CollectionBindHandle(() =>
            {
                source.ListUpdated -= Handler;
                converted.Clear();
                inner.Dispose();
            });

            void Handler(object? _, ListUpdateEventArgs<TSourceItem> args)
            {
                switch (args)
                {
                    case IListItemAddedEventArgs<TSourceItem> added:
                        converted.MultiInsert(added.Indexes, added.AddedItems.Select(converter));
                        break;
                    // Cleared 派生自 Removed，必须先判。
                    case IListItemClearedEventArgs<TSourceItem>:
                        converted.Clear();
                        break;
                    case IListItemRemovedEventArgs<TSourceItem> removed:
                        converted.MultiRemove(removed.Indexes);
                        break;
                    case IListItemReplacedEventArgs<TSourceItem> replaced:
                        converted.MultiReplace(replaced.Indexes, replaced.NewItems.Select(converter));
                        break;
                    case IListItemMovedEventArgs<TSourceItem> moved:
                        converted.MultiMove(moved.OldIndexes.Zip(moved.NewIndexes));
                        break;
                    case IListResetEventArgs<TSourceItem> reset:
                        converted.Clear();
                        converted.AddRange(reset.CollectionView.Select(converter));
                        break;
                }
            }
        }
    }

    private sealed class CollectionBindHandle(Action dispose) : IBindHandle
    {
        private bool _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, true)) return;
            dispose();
        }
    }
}
