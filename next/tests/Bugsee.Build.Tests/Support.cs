using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Safety;
using Bugsee.Build.Upload;

namespace Bugsee.Build.Tests;

/// <summary>A unique temp directory removed on dispose. Fixture trees only; never the repo.</summary>
internal sealed class TempDir : IDisposable
{
    public string Path { get; }

    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bugsee-build-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Combine(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());

    public string WriteFile(string relative, byte[] bytes)
    {
        var full = Combine(relative.Split('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
        return full;
    }

    public string WriteText(string relative, string text) => WriteFile(relative, new UTF8Encoding(false).GetBytes(text));

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

internal sealed class ListLog : IToolLog
{
    public List<string> Lines { get; } = new();
    public void Info(string message) => Lines.Add("I:" + message);
    public void Detail(string message) => Lines.Add("D:" + message);
    public void Warn(string message) => Lines.Add("W:" + message);
    public void Error(string message) => Lines.Add("E:" + message);
    public string All => string.Join("\n", Lines);
}

internal sealed class NoDelay : IDelayer
{
    public List<TimeSpan> Delays { get; } = new();
    public Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        Delays.Add(delay);
        ct.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}

internal sealed record CapturedRequest(HttpMethod Method, string Url, Dictionary<string, string> Headers, byte[] Body, string ContentType);

/// <summary>Scripted fake HTTP handler. Never opens a socket.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _script = new();
    public List<CapturedRequest> Requests { get; } = new();

    public FakeHandler Respond(HttpStatusCode code, Action<HttpResponseMessage>? configure = null)
    {
        _script.Enqueue((_, _) =>
        {
            var r = new HttpResponseMessage(code);
            configure?.Invoke(r);
            return Task.FromResult(r);
        });
        return this;
    }

    public FakeHandler Throw(Exception e)
    {
        _script.Enqueue((_, _) => throw e);
        return this;
    }

    public FakeHandler Run(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> f)
    {
        _script.Enqueue(f);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        byte[] body = Array.Empty<byte>();
        var contentType = string.Empty;
        if (request.Content != null)
        {
            body = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            contentType = request.Content.Headers.ContentType?.ToString() ?? string.Empty;
        }
        Requests.Add(new CapturedRequest(request.Method, request.RequestUri!.ToString(), headers, body, contentType));
        if (_script.Count == 0)
        {
            throw new InvalidOperationException("FakeHandler script exhausted");
        }
        return await _script.Dequeue()(request, cancellationToken);
    }
}

internal sealed class FakeRunner : IProcessRunner
{
    public List<ProcessSpec> Specs { get; } = new();
    public Func<ProcessSpec, ProcessRunResult> Result { get; set; } = _ => new ProcessRunResult(true, 0);

    public Task<ProcessRunResult> RunAsync(ProcessSpec spec, CancellationToken ct)
    {
        Specs.Add(spec);
        return Task.FromResult(Result(spec));
    }
}

internal sealed class FakeLauncher : IDetachedLauncher
{
    public List<ProcessSpec> Started { get; } = new();
    public bool Succeeds { get; set; } = true;
    public bool Start(ProcessSpec spec)
    {
        Started.Add(spec);
        return Succeeds;
    }
}

/// <summary>Obviously fake values and a dead endpoint (workbook 10.6). Nothing here can reach a real service.</summary>
internal static class Fake
{
    public const string Endpoint = "https://upload.example.invalid";
    /// <summary>A recognisable token, so any leak is found by a plain substring search.</summary>
    public const string Token = "tok-LEAKCANARY-9f3a71-not-a-real-token";
}

internal static class Builders
{
    public static byte[] Elf(bool symtab, bool debugInfo, string? buildIdHex)
    {
        var sections = new List<(string Name, uint Type, byte[] Data)>();
        if (symtab) sections.Add((".symtab", 2, new byte[24]));
        if (debugInfo) sections.Add((".debug_info", 1, new byte[8]));
        if (buildIdHex != null)
        {
            var desc = Convert.FromHexString(buildIdHex);
            var note = new byte[12 + 4 + desc.Length];
            BitConverter.GetBytes(4).CopyTo(note, 0);
            BitConverter.GetBytes(desc.Length).CopyTo(note, 4);
            BitConverter.GetBytes(3).CopyTo(note, 8);
            Encoding.ASCII.GetBytes("GNU\0").CopyTo(note, 12);
            desc.CopyTo(note, 16);
            sections.Add((".note.gnu.build-id", 7, note));
        }
        var names = new StringBuilder("\0");
        var nameAt = new List<int> { 0 };
        foreach (var s in sections)
        {
            nameAt.Add(names.Length);
            names.Append(s.Name).Append('\0');
        }
        var shstrAt = names.Length;
        names.Append(".shstrtab\0");
        sections.Add((".shstrtab", 3, Encoding.ASCII.GetBytes(names.ToString())));
        nameAt.Add(shstrAt);

        var ms = new MemoryStream();
        ms.Write(new byte[64]);
        var offsets = new List<long> { 0 };
        foreach (var s in sections)
        {
            offsets.Add(ms.Position);
            ms.Write(s.Data);
        }
        var shoff = ms.Position;
        var count = sections.Count + 1;
        ms.Write(new byte[64]); // null section
        for (var i = 0; i < sections.Count; i++)
        {
            var h = new byte[64];
            BitConverter.GetBytes((uint)nameAt[i + 1]).CopyTo(h, 0);
            BitConverter.GetBytes(sections[i].Type).CopyTo(h, 4);
            BitConverter.GetBytes((ulong)offsets[i + 1]).CopyTo(h, 0x18);
            BitConverter.GetBytes((ulong)sections[i].Data.Length).CopyTo(h, 0x20);
            ms.Write(h);
        }
        var bytes = ms.ToArray();
        bytes[0] = 0x7F; bytes[1] = (byte)'E'; bytes[2] = (byte)'L'; bytes[3] = (byte)'F'; bytes[4] = 2; bytes[5] = 1; bytes[6] = 1;
        BitConverter.GetBytes((ulong)shoff).CopyTo(bytes, 0x28);
        BitConverter.GetBytes((ushort)64).CopyTo(bytes, 0x3A);
        BitConverter.GetBytes((ushort)count).CopyTo(bytes, 0x3C);
        BitConverter.GetBytes((ushort)(count - 1)).CopyTo(bytes, 0x3E);
        return bytes;
    }

    private static byte[] MachOThin(byte[] uuid)
    {
        var b = new byte[32 + 24];
        BitConverter.GetBytes(0xFEEDFACFu).CopyTo(b, 0);
        BitConverter.GetBytes(1u).CopyTo(b, 16);   // ncmds
        BitConverter.GetBytes(24u).CopyTo(b, 20);  // sizeofcmds
        BitConverter.GetBytes(0x1Bu).CopyTo(b, 32);
        BitConverter.GetBytes(24u).CopyTo(b, 36);
        uuid.CopyTo(b, 40);
        return b;
    }

    public static byte[] MachO(byte[] uuid) => MachOThin(uuid);

    public static byte[] FatMachO(params byte[][] uuids)
    {
        var slices = uuids.Select(MachOThin).ToArray();
        var ms = new MemoryStream();
        void Be(uint v) { ms.WriteByte((byte)(v >> 24)); ms.WriteByte((byte)(v >> 16)); ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)v); }
        Be(0xCAFEBABE);
        Be((uint)slices.Length);
        var offset = 8 + 20 * slices.Length;
        foreach (var s in slices)
        {
            Be(0); Be(0); Be((uint)offset); Be((uint)s.Length); Be(0);
            offset += s.Length;
        }
        foreach (var s in slices) ms.Write(s);
        return ms.ToArray();
    }

    public static byte[] Uuid(byte seed) => Enumerable.Range(0, 16).Select(i => (byte)(seed + i)).ToArray();

    public static string Mapping(string? id) =>
        "# compiler: R8\n# compiler_version: 8.5.35\n" + (id != null ? "# pg_map_id: " + id + "\n" : "") +
        "com.example.Foo -> a.a:\n    int bar -> a\n";
}

internal static class Assemblies
{
    /// <summary>Two real managed assemblies with real portable PDBs: this library and the test assembly itself.</summary>
    public static (string Dll, string Pdb) Library => Of(typeof(Bugsee.Build.SymbolTool).Assembly.Location);
    public static (string Dll, string Pdb) Tests => Of(typeof(Assemblies).Assembly.Location);

    private static (string, string) Of(string dll)
    {
        var pdb = System.IO.Path.ChangeExtension(dll, ".pdb");
        if (!File.Exists(pdb)) throw new InvalidOperationException("fixture pdb missing next to the test assemblies");
        return (dll, pdb);
    }
}
