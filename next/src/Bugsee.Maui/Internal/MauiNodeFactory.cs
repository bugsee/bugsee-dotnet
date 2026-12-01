using System.Collections.Generic;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Internal.Maui
{
    /// <summary>One node per element for the life of one walk, so the walk's cycle check sees the same object twice.</summary>
    internal sealed class MauiNodeFactory
    {
        private readonly Dictionary<object, MauiViewNode> _nodes = new Dictionary<object, MauiViewNode>(ReferenceEqualityComparer.Instance);

        public MauiNodeFactory(bool includeAutomationIds)
        {
            IncludeAutomationIds = includeAutomationIds;
        }

        public bool IncludeAutomationIds { get; }

        public MauiViewNode For(Element element)
        {
            if (!_nodes.TryGetValue(element, out var node))
            {
                node = new MauiViewNode(element, this);
                _nodes[element] = node;
            }
            return node;
        }
    }
}
