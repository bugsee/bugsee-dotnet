using BugseePlugin;

namespace Bugsee.Playground.Core;

public sealed record CheckoutStep(string Operation, string Description, TimeSpan Duration);

/// <summary>The fake checkout of the Perf tab: a transaction with one child span per step, about 1.2 s in all.</summary>
public static class CheckoutPlan
{
    public const string TransactionName = "checkout";
    public const string TransactionOperation = "pg.checkout";

    public static IReadOnlyList<CheckoutStep> Steps { get; } = new[]
    {
        new CheckoutStep("pg.cart", "validate cart", TimeSpan.FromMilliseconds(200)),
        new CheckoutStep("pg.address", "verify address", TimeSpan.FromMilliseconds(150)),
        new CheckoutStep("pg.payment", "charge card", TimeSpan.FromMilliseconds(600)),
        new CheckoutStep("pg.confirm", "send confirmation", TimeSpan.FromMilliseconds(250)),
    };

    public static TimeSpan Total { get; } = TimeSpan.FromTicks(Steps.Sum(s => s.Duration.Ticks));

    /// <summary>How long the "slow render" action blocks the UI thread: past the 700 ms frozen-frame threshold.</summary>
    public static TimeSpan SlowRender { get; } = TimeSpan.FromMilliseconds(800);
}

public static class CheckoutRunner
{
    /// <summary>
    /// Runs every step as a child of <paramref name="transaction"/> (started, awaited via <paramref name="delay"/>, finished Ok), then finishes the transaction.
    /// When <paramref name="failAtStep"/> is the index of a step, that child and the transaction finish with Error and the run stops there.
    /// </summary>
    public static async Task<bool> RunAsync(IBugseeTransaction transaction, Func<TimeSpan, Task> delay, int failAtStep = -1)
    {
        for (var i = 0; i < CheckoutPlan.Steps.Count; i++)
        {
            var step = CheckoutPlan.Steps[i];
            var child = transaction.StartChild(step.Operation, step.Description);
            try
            {
                if (i == failAtStep)
                {
                    child.Finish(BugseeSpanStatus.Error);
                    transaction.Finish(BugseeSpanStatus.Error);
                    return false;
                }
                await delay(step.Duration).ConfigureAwait(false);
                child.Finish(BugseeSpanStatus.Ok);
            }
            catch (OperationCanceledException)
            {
                child.Finish(BugseeSpanStatus.Cancelled);
                transaction.Finish(BugseeSpanStatus.Cancelled);
                throw;
            }
        }
        transaction.Finish(BugseeSpanStatus.Ok);
        return true;
    }
}
