namespace Bugsee.Playground.Core;

/// <summary>Every <see cref="ActionDescriptor"/> of the tabs, in one list (Home and Setup use controls, not descriptors, apart from the Home buttons the page declares).</summary>
public static class ActionIndex
{
    public static IReadOnlyList<ActionDescriptor> All { get; } = CaptureActions.All
        .Concat(NetworkScenarios.All.Select(s => s.Descriptor))
        .Concat(PerfActions.All)
        .Concat(ReportsActions.All)
        .Concat(DataActions.All)
        .Concat(PrivacyActions.All)
        .Concat(ErrorsActions.All)
        .Concat(CrashActions.All.Select(CrashActions.For))
        .ToArray();
}
