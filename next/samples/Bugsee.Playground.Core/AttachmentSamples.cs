namespace Bugsee.Playground.Core;

/// <summary>The documented limits of report attachments (docs/facade/p5-exceptions-reports.md): 5 per report, 3 MiB each.</summary>
public static class AttachmentLimits
{
    public const int MaxPerReport = 5;
    public const int MaxBytes = 3 * 1024 * 1024;
}

/// <summary>One file to attach in a demo.</summary>
public sealed record SampleAttachment(string Name, string MimeType, byte[] Bytes);

/// <summary>Ready-made attachments: text, a tiny PNG, a file one byte over the limit and a batch beyond the count limit.</summary>
public static class AttachmentSamples
{
    public static SampleAttachment Text() => throw new NotImplementedException();

    public static SampleAttachment Image() => throw new NotImplementedException();

    /// <summary>Exactly <see cref="AttachmentLimits.MaxBytes"/> bytes: accepted.</summary>
    public static SampleAttachment AtLimit() => throw new NotImplementedException();

    /// <summary>One byte more than <see cref="AttachmentLimits.MaxBytes"/>: refused.</summary>
    public static SampleAttachment TooLarge() => throw new NotImplementedException();

    /// <summary><paramref name="count"/> small text files with distinct names.</summary>
    public static IReadOnlyList<SampleAttachment> Many(int count) => throw new NotImplementedException();
}
