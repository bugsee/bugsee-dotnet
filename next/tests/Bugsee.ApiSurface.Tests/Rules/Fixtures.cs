#nullable disable
using System;
using System.Threading.Tasks;

// Deliberately BAD public API, in the test assembly, so the rule tests can prove each rule is able to fail.
// Never shipped. The rules are run over this namespace only.
namespace BugseePlugin.ApiSurface.Tests.Fixtures
{
    public class BadNullability
    {
        public string Name(string input) => input;
    }

    public delegate string BadDelegate(string input);

    public class BadAsync
    {
        public Task Flush() => Task.CompletedTask;

        public Task<int> Count() => Task.FromResult(1);

        public ValueTask Poke() => default;

        public async void FireAndForget() => await Task.Yield();
    }

    public class BadObsolete
    {
        [Obsolete]
        public void NoMessage()
        {
        }

        [Obsolete("use something else", true)]
        public void Erroring()
        {
        }
    }

#nullable enable
    public delegate string GoodDelegate(string? input);

    public class GoodSurface
    {
        public string Name(string? input) => input ?? string.Empty;

        public Task FlushAsync() => Task.CompletedTask;

        [Obsolete("use FlushAsync", false)]
        public void Old()
        {
        }

        public static int Shared => 1;

        public static int OnlyStatic() => 1;
    }

    public interface IGoodSurface
    {
        string Name(string? input);

        Task FlushAsync();

        void Old();

        int Shared { get; }
    }

    public static class MirrorStaticBad
    {
        public static int Present() => 1;

        public static int MissingOnInterface() => 1;

        public static string Different(int x) => string.Empty;
    }

    public interface IMirrorBad
    {
        int Present();

        int OnlyOnInterface();

        string Different(string x);
    }
}
