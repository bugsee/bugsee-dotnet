namespace Bugsee.Playground.Core;

/// <summary>One Network button: its descriptor, how to build the request against a <see cref="DemoApi"/>, and an optional client timeout.</summary>
public sealed record NetworkScenario(ActionDescriptor Descriptor, Func<DemoApi, HttpRequestMessage> Build, TimeSpan? Timeout = null);

/// <summary>The HttpClient scenarios of the Capture tab.</summary>
public static class NetworkScenarios
{
    public static IReadOnlyList<NetworkScenario> All => throw new NotImplementedException();
}
