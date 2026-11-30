using Bugsee.Build.Cli;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

/// <summary>The dead-endpoint guard switch (workbook 10.6.3a), shared by the CLI and the MSBuild task.</summary>
internal static class EndpointGuard
{
    /// <summary>Returns the services to use (spawning wrapped by the guard when it is on), or null with a refusal.</summary>
    public static UploadServices? Apply(IToolEnvironment env, string? endpoint, UploadServices services, bool nothingWillBeSent, out string? refusal)
    {
        refusal = null;
        // A dry run (or a run with no token, which skips) never sends or spawns anything, so there is nothing to guard.
        if (nothingWillBeSent || env.Get(ToolDefaults.DeadEndpointOnlyVariable) != "1")
        {
            return services;
        }
        if (!EndpointPolicy.IsDead(endpoint))
        {
            refusal = "The dead-endpoint guard is on and the endpoint is missing or not a loopback/.invalid endpoint; nothing was sent.";
            return null;
        }
        return new UploadServices
        {
            HttpHandlerFactory = services.HttpHandlerFactory,
            ProcessRunner = new GuardedProcessRunner(services.ProcessRunner, true),
            Launcher = new GuardedDetachedLauncher(services.Launcher, true),
            Delayer = services.Delayer,
            Random = services.Random,
            Time = services.Time,
        };
    }
}
