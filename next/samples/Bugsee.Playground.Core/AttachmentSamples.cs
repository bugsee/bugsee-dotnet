using System.Text;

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
    // A 1x1 opaque PNG.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public static SampleAttachment Text() =>
        new("playground-note.txt", "text/plain", Encoding.UTF8.GetBytes("Bugsee Playground attachment: plain text, a few bytes."));

    public static SampleAttachment Image() => new("playground-pixel.png", "image/png", (byte[])OnePixelPng.Clone());

    /// <summary>Exactly <see cref="AttachmentLimits.MaxBytes"/> bytes: accepted.</summary>
    public static SampleAttachment AtLimit() => new("playground-3mib.bin", "application/octet-stream", new byte[AttachmentLimits.MaxBytes]);

    /// <summary>One byte more than <see cref="AttachmentLimits.MaxBytes"/>: refused.</summary>
    public static SampleAttachment TooLarge() => new("playground-too-large.bin", "application/octet-stream", new byte[AttachmentLimits.MaxBytes + 1]);

    /// <summary><paramref name="count"/> small text files with distinct names.</summary>
    public static IReadOnlyList<SampleAttachment> Many(int count) =>
        Enumerable.Range(1, count).Select(i => new SampleAttachment($"playground-file-{i}.txt", "text/plain", Encoding.UTF8.GetBytes("file " + i))).ToArray();
}
