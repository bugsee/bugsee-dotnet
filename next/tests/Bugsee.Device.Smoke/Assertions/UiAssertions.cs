using System;
using System.Collections.Generic;
using BugseePlugin.Device.Smoke.Evidence;

namespace BugseePlugin.Device.Smoke.Assertions;

public static class UiAssertions
{
    public static IReadOnlyList<Check> SecureView(RunEvidence run, IReadOnlyList<string> secretTexts, string secureAutomationId) => throw new NotImplementedException();

    public static IReadOnlyList<Check> ViewHierarchy(RunEvidence run, IReadOnlyList<string> forbiddenTexts) => throw new NotImplementedException();
}
