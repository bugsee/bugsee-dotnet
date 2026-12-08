namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// What the facade hands out instead of <c>null</c> when a span or transaction cannot be started (invalid arguments, a parent that is
    /// already finished): app code can chain and dispose it without a null check. It records nothing and reports
    /// <see cref="IBugseeSpan.IsFinished"/>.
    /// </summary>
    internal sealed class NoopSpan : IBugseeTransaction
    {
        public static NoopSpan Instance { get; } = new NoopSpan();

        public string Operation => string.Empty;

        public string? Description => null;

        public string? Name => null;

        public bool IsFinished => true;

        public IBugseeSpan SetName(string name) => this;

        public IBugseeSpan SetDescription(string? description) => this;

        public IBugseeSpan SetAttribute(string key, object value) => this;

        public IBugseeSpan SetStatus(BugseeSpanStatus status) => this;

        public IBugseeSpan StartChild(string operation, string? description = null) => this;

        public void Finish(BugseeSpanStatus? status = null)
        {
        }

        public void Dispose()
        {
        }
    }
}
