using System.Collections.Generic;
using System.Linq;

using Godot;

using KirisameY.BindingBridge.CollectionBinding;
using KirisameY.BindingBridge.CollectionBinding.Resolver;

namespace BabelRushR.Game.Binding;

public sealed class ContainerCollectionTargetEndpointResolver : ICollectionEndpointTargetResolver
{
    private ContainerCollectionTargetEndpointResolver() { }

    public static ContainerCollectionTargetEndpointResolver Instance => field ??= new();

    public ICollectionObserverEndpointBase<TObject, TElement>? Resolve<TObject, TElement>() where TObject : class
    {
        if (!typeof(TObject).IsAssignableTo(typeof(Container))) return null;
        if (!typeof(TElement).IsAssignableTo(typeof(Node))) return null;

        return new ContainerNodeListObserverEndpoint<TObject, TElement>();
    }

    private sealed class ContainerNodeListObserverEndpoint<TContainer, TNode> : IListObserverEndpoint<TContainer, TNode>
        where TContainer : class
    {
        public void ListItemAdded(TContainer obj, IEnumerable<TNode> added, IEnumerable<int>? indexes)
        {
            var container = AsContainer(obj);
            if (!GodotObject.IsInstanceValid(container)) return;

            if (indexes is null)
            {
                foreach (var item in added) container.AddChild(AsNode(item));
            }
            else
            {
                foreach (var (index, item) in indexes.Zip(added))
                {
                    var node = AsNode(item);
                    container.AddChild(node);
                    container.MoveChild(node, index);
                }
            }
        }

        public void ListItemRemoved(TContainer obj, IEnumerable<TNode> removed, IEnumerable<int>? indexes)
        {
            var container = AsContainer(obj);
            if (!GodotObject.IsInstanceValid(container)) return;

            if (indexes is not null)
            {
                foreach (var index in indexes.Reverse())
                    Detach(container, container.GetChild(index));
            }
            else
            {
                foreach (var item in removed)
                {
                    var node = AsNode(item);
                    if (GodotObject.IsInstanceValid(node)) Detach(container, node);
                }
            }
        }

        public void ListItemReplaced(TContainer obj, IEnumerable<TNode> oldItems, IEnumerable<TNode> newItems, IEnumerable<int>? indexes)
        {
            var container = AsContainer(obj);
            if (!GodotObject.IsInstanceValid(container)) return;

            if (indexes is not null)
            {
                foreach (var (index, newItem) in indexes.Zip(newItems))
                {
                    Detach(container, container.GetChild(index));
                    var node = AsNode(newItem);
                    container.AddChild(node);
                    container.MoveChild(node, index);
                }
            }
            else
            {
                foreach (var (oldItem, newItem) in oldItems.Zip(newItems))
                {
                    var oldNode = AsNode(oldItem);
                    var index = GodotObject.IsInstanceValid(oldNode) && oldNode.GetParent() == container
                        ? oldNode.GetIndex()
                        : -1;
                    if (GodotObject.IsInstanceValid(oldNode)) Detach(container, oldNode);

                    var newNode = AsNode(newItem);
                    container.AddChild(newNode);
                    if (index >= 0) container.MoveChild(newNode, index);
                }
            }
        }

        public void ListItemMoved(TContainer obj, IEnumerable<TNode> items, IEnumerable<int> oldIndexes, IEnumerable<int> newIndexes)
        {
            var container = AsContainer(obj);
            if (!GodotObject.IsInstanceValid(container)) return;

            foreach (var (oldIndex, newIndex) in oldIndexes.Zip(newIndexes))
                container.MoveChild(container.GetChild(oldIndex), newIndex);
        }

        public void ListReset(TContainer obj, IReadOnlyList<TNode> listView)
        {
            var container = AsContainer(obj);
            if (!GodotObject.IsInstanceValid(container)) return;

            foreach (var child in container.GetChildren())
                Detach(container, child);

            foreach (var item in listView)
                container.AddChild(AsNode(item));
        }

        private static Container AsContainer(TContainer obj) => (Container)(object)obj;

        private static Node AsNode(TNode item) => (Node)(object)item!;

        private static void Detach(Container container, Node child)
        {
            if (child.GetParent() == container) container.RemoveChild(child);
            child.QueueFree();
        }
    }
}
