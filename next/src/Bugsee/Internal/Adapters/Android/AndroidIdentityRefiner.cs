using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Identity;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Identity refinement (workbook 2.4, Part 3). The wrapper is registered natively with type and version only; once the
/// managed runtime knows more, a NEW <see cref="WrapperIdentity"/> replaces the old one and is handed to the Java adapter's
/// <c>refineIdentity</c>, which swaps its immutable snapshot in place. The registered wrapper object and its channel do
/// not change (binding-surface.md), so nothing is re-registered and no channel is lost. One thread at a time (5.1.2).
/// </summary>
internal sealed class AndroidIdentityRefiner
{
    private readonly IdentityHolder _holder;
    private readonly IAndroidWrapperNative _native;
    private readonly object _gate = new object();

    public AndroidIdentityRefiner(IdentityHolder holder, IAndroidWrapperNative native)
    {
        _holder = holder ?? throw new ArgumentNullException(nameof(holder));
        _native = native ?? throw new ArgumentNullException(nameof(native));
    }

    /// <summary>Does the native copy of the type string spell it like the managed one (2.4.3)?</summary>
    public bool TypeSpellingMatches() => WrapperIdentity.IsSameTypeSpelling(_native.WrapperTypeString);

    /// <summary>Push the refined identity native, then replace the managed one (only on a successful push). Returns the identity that was replaced.</summary>
    public WrapperIdentity Refine(string? version, string? build, IEnumerable<KeyValuePair<string, object?>>? context)
    {
        lock (_gate)
        {
            var next = _holder.Current.Refine(version, build, context);
            Push(next); // if this throws the holder is untouched, so managed and Java identity cannot diverge
            return _holder.Replace(next);
        }
    }

    /// <summary>Push the current identity native again (after a native restart of the wrapper object, if one ever happens).</summary>
    public void PushCurrent()
    {
        lock (_gate) { Push(_holder.Current); }
    }

    private void Push(WrapperIdentity identity) => _native.RefineIdentity(identity.Version, identity.Build, identity.Context);
}
