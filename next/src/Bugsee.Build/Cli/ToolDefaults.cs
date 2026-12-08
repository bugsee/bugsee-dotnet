namespace Bugsee.Build.Cli;

/// <summary>
/// Names of the tool's OWN inputs. They are proposals, not workbook facts: the workbook says "the token variable" and
/// "the endpoint" (16.11) without naming them. Documented in docs/build/README.md (open questions).
/// </summary>
internal static class ToolDefaults
{
    public const string TokenEnvironmentVariable = "BUGSEE_APP_TOKEN";
    public const string EndpointEnvironmentVariable = "BUGSEE_ENDPOINT";
    /// <summary>When "1", the tool refuses to spawn or send anywhere but a dead endpoint (workbook 10.6.3a).</summary>
    public const string DeadEndpointOnlyVariable = "BUGSEE_TOOL_DEAD_ENDPOINT_ONLY";
    public const int DefaultTotalSeconds = 300;      // workbook 16.18: the synchronous source-map upload uses a 5 minute timeout
    public const int DefaultAttemptSeconds = 120;
}
