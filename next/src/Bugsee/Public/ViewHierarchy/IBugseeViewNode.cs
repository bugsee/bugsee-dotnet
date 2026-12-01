using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// The only thing the Bugsee view-hierarchy walk sees of a UI framework. By design NO member can return text a user
    /// sees (labels, entries, titles, placeholders, accessibility strings): the walk cannot leak what it cannot read.
    /// Two identifier-like strings are allowed: <see cref="AutomationId"/> and <see cref="StyleId"/>; both are capped and
    /// filtered by the walk, and neither is ever read for a hidden or secure node. Every member is read inside its own
    /// guard: a member that throws costs only what it describes (see the Bugsee view-hierarchy documentation).
    /// </summary>
    /// <remarks>Without a native SDK: nothing here is invoked.</remarks>
    public interface IBugseeViewNode
    {
        /// <summary>What the node is.</summary>
        BugseeViewNodeKind Kind { get; }

        /// <summary>The runtime type's full name without generic arity. Replaced by <see cref="BaseTypeName"/> when it is not a plain identifier.</summary>
        string TypeName { get; }

        /// <summary>The nearest well-known framework base type's full name, when it differs from <see cref="TypeName"/>.</summary>
        string? BaseTypeName { get; }

        /// <summary>A developer-assigned automation identifier, or null. Capped at 99 characters; not sent for secure nodes.</summary>
        string? AutomationId { get; }

        /// <summary>A developer-assigned element name (for example the XAML x:Name), or null. Sent only when it is a code identifier of at most 64 characters.</summary>
        string? StyleId { get; }

        /// <summary>The framework's own visible flag. A node that is not visible is dropped with its whole subtree.</summary>
        bool IsVisible { get; }

        /// <summary>The framework's own opacity, 0 to 1. A node at or below 0.001 is dropped with its whole subtree.</summary>
        double Opacity { get; }

        /// <summary>The framework's own enabled flag.</summary>
        bool IsEnabled { get; }

        /// <summary>Whether the node lets input through to what is behind it.</summary>
        bool InputTransparent { get; }

        /// <summary>The framework's z-index. Children are reported back to front by it (stable for equal values).</summary>
        int ZIndex { get; }

        /// <summary>True for a node that holds secret input (a password entry, a view the app marked secure). A secure node is reported alone, with nothing below it.</summary>
        bool IsSecureBoundary { get; }

        /// <summary>What the node shows when it is not made of child views.</summary>
        BugseeViewContentKind Content { get; }

        /// <summary>
        /// The native view behind the node (an <c>Android.Views.View</c> or <c>UIKit.UIView</c>; for a window, the native window
        /// owner), or null. Bounds are always read from this object, never computed from framework layout numbers.
        /// </summary>
        object? PlatformHandle { get; }

        /// <summary>The node's children in framework order. May throw; the walk guards each call.</summary>
        IReadOnlyList<IBugseeViewNode> Children { get; }
    }
}
