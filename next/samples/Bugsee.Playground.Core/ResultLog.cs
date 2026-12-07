namespace Bugsee.Playground.Core;

/// <summary>A bounded log of what the actions on a screen returned or threw, newest first.</summary>
public sealed class ResultLog
{
    public ResultLog(int capacity = 50) => throw new NotImplementedException();

    public int Capacity => throw new NotImplementedException();
    public int Count => throw new NotImplementedException();
    public IReadOnlyList<string> Lines => throw new NotImplementedException();

    public event EventHandler? Changed;

    public void Add(string line) => throw new NotImplementedException();

    public void Clear() => throw new NotImplementedException();

    public static string FormatValue(object? value) => throw new NotImplementedException();

    public static string FormatException(Exception exception) => throw new NotImplementedException();

    public void Run(Action call) => throw new NotImplementedException();

    public void Run<T>(Func<T> call) => throw new NotImplementedException();

    public Task RunAsync(Func<Task> call) => throw new NotImplementedException();

    public Task RunValueAsync<T>(Func<Task<T>> call) => throw new NotImplementedException();

    private void Raise() => Changed?.Invoke(this, EventArgs.Empty);
}
