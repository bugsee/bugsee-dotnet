namespace Bugsee.Playground.Core;

/// <summary>A Bugsee app token: a UUID. iOS and Android are separate Bugsee apps, so the Playground keeps one per platform.</summary>
public static class AppToken
{
    public static bool IsValid(string? value) => throw new NotImplementedException();

    public static string Normalize(string value) => throw new NotImplementedException();
}
