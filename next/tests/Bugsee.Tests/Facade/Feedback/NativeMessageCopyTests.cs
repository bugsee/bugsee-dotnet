using System;
using System.Collections;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Feedback;
using Xunit;

namespace BugseePlugin.Tests.Facade.Feedback;

/// <summary>The copy of the SDK's message list runs inside a JNI callback, so it must never throw (an exception there unwinds into Java).</summary>
public class NativeMessageCopyTests
{
    private sealed class HostileList : IList<string>
    {
        public bool ThrowCount { get; init; }
        public bool ThrowCopy { get; init; }
        public int Count => ThrowCount ? throw new InvalidOperationException("SECRET-NATIVE") : 2;
        public void CopyTo(string[] array, int arrayIndex)
        {
            if (ThrowCopy) throw new InvalidOperationException("SECRET-NATIVE");
            array[arrayIndex] = "a";
            array[arrayIndex + 1] = "b";
        }
        public bool IsReadOnly => true;
        public string this[int index] { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public IEnumerator<string> GetEnumerator() => throw new NotSupportedException();
        IEnumerator IEnumerable.GetEnumerator() => throw new NotSupportedException();
        public int IndexOf(string item) => -1;
        public void Insert(int index, string item) { }
        public void RemoveAt(int index) { }
        public void Add(string item) { }
        public void Clear() { }
        public bool Contains(string item) => false;
        public bool Remove(string item) => false;
    }

    [Fact]
    public void ANullListGivesAnEmptyArray() => Assert.Empty(NativeMessages.CopyOrEmpty(null));

    [Fact]
    public void AFailingCountGivesAnEmptyArray() => Assert.Empty(NativeMessages.CopyOrEmpty(new HostileList { ThrowCount = true }));

    [Fact]
    public void AFailingCopyGivesAnEmptyArray() => Assert.Empty(NativeMessages.CopyOrEmpty(new HostileList { ThrowCopy = true }));

    [Fact]
    public void AGoodListIsCopiedInOrder() => Assert.Equal(new[] { "a", "b" }, NativeMessages.CopyOrEmpty(new HostileList()));

    [Fact]
    public void TheAndroidListenerCopiesThroughTheGuard()
    {
        var path = System.IO.Path.Combine(RepoPaths.NextRoot, "src/Bugsee.Feedback/Platforms/Android/AndroidFeedbackNative.cs");
        var code = System.IO.File.ReadAllText(path);
        Assert.Contains("NativeMessages.CopyOrEmpty(", code);
        Assert.DoesNotContain("newMessages.Count", code);
        Assert.DoesNotContain("CopyTo(", code);
    }
}
