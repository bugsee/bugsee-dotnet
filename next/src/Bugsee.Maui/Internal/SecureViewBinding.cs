using System;
using System.Runtime.CompilerServices;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Internal.Maui
{
    /// <summary>
    /// Keeps the native secure-view registration of an element in step with BugseeSecure.IsSecure: registered when the element is
    /// marked and has a handler, moved when the handler is replaced, removed when the mark is cleared or the handler disconnects.
    /// Nothing here throws into app code.
    /// </summary>
    internal static class SecureViewBinding
    {
        private sealed class State
        {
            public object? Registered;
            public bool Hooked;
        }

        private static readonly ConditionalWeakTable<Element, State> States = new();

        public static void OnMarkChanged(BindableObject bindable, object? oldValue, object? newValue)
        {
            try
            {
                if (bindable is not Element element)
                {
                    return;
                }
                var state = States.GetOrCreateValue(element);
                if (newValue is true)
                {
                    if (!state.Hooked)
                    {
                        state.Hooked = true;
                        element.HandlerChanging += OnHandlerChanging;
                        element.HandlerChanged += OnHandlerChanged;
                    }
                    Register(element, state);
                }
                else
                {
                    if (state.Hooked)
                    {
                        state.Hooked = false;
                        element.HandlerChanging -= OnHandlerChanging;
                        element.HandlerChanged -= OnHandlerChanged;
                    }
                    Unregister(state);
                }
            }
            catch (Exception)
            {
                // never into app code
            }
        }

        private static void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
        {
            try
            {
                if (sender is Element element && States.TryGetValue(element, out var state))
                {
                    Unregister(state);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void OnHandlerChanged(object? sender, EventArgs e)
        {
            try
            {
                if (sender is Element element && States.TryGetValue(element, out var state) && state.Hooked)
                {
                    Register(element, state);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Register(Element element, State state)
        {
            var native = MauiHandles.Read(element.Handler);
            if (native == null || ReferenceEquals(native, state.Registered))
            {
                return;
            }
            Unregister(state);
            var sink = SecureViewSink.Current;
            if (sink == null)
            {
                return;
            }
            state.Registered = native;
            sink.Add(native);
        }

        private static void Unregister(State state)
        {
            var native = state.Registered;
            if (native == null)
            {
                return;
            }
            state.Registered = null;
            SecureViewSink.Current?.Remove(native);
        }
    }
}
