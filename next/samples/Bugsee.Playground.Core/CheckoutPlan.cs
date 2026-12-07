using BugseePlugin;

namespace Bugsee.Playground.Core;

public sealed record CheckoutStep(string Operation, string Description, TimeSpan Duration);

/// <summary>The fake checkout of the Perf tab: a transaction with one child span per step, about 1.2 s in all.</summary>
public static class CheckoutPlan
{
    public const string TransactionName = "checkout";
    public const string TransactionOperation = "pg.checkout";

    public static IReadOnlyList<CheckoutStep> Steps => throw new NotImplementedException();

    public static TimeSpan Total => throw new NotImplementedException();

    /// <summary>How long the "slow render" action blocks the UI thread: past the 700 ms frozen-frame threshold.</summary>
    public static TimeSpan SlowRender => throw new NotImplementedException();
}

public static class CheckoutRunner
{
    /// <summary>
    /// Runs every step as a child of <paramref name="transaction"/> (started, awaited via <paramref name="delay"/>, finished Ok), then finishes the transaction.
    /// When <paramref name="failAtStep"/> is the index of a step, that child and the transaction finish with Error and the run stops there.
    /// </summary>
    public static Task<bool> RunAsync(IBugseeTransaction transaction, Func<TimeSpan, Task> delay, int failAtStep = -1) => throw new NotImplementedException();
}
