using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

internal sealed record ProcessSpec(
    string FileName,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Environment,
    string? EndpointForGuard,
    string? RawArguments = null);

internal sealed record ProcessRunResult(bool Started, int ExitCode);

internal interface IProcessRunner
{
    Task<ProcessRunResult> RunAsync(ProcessSpec spec, CancellationToken ct);
}

/// <summary>Starts a process and returns without waiting for it (workbook 16.12: the build does not wait on the upload).</summary>
internal interface IDetachedLauncher
{
    bool Start(ProcessSpec spec);
}

/// <summary>
/// The child gets no console and no stdin and its pipes are left alone: it writes its own log file, so nothing
/// it prints can hold the build's output open or reach the build log. Not waited for, not killed with the build.
/// </summary>
internal sealed class SystemDetachedLauncher : IDetachedLauncher
{
    public bool Start(ProcessSpec spec)
    {
        var info = ProcessStartFactory.Create(spec);
        try
        {
            var process = Process.Start(info);
            if (process == null)
            {
                return false;
            }
            process.StandardInput.Close();
            process.Dispose();
            return true;
        }
        catch (Exception e) when (e is Win32Exception || e is InvalidOperationException || e is PlatformNotSupportedException)
        {
            return false;
        }
    }
}

internal sealed class GuardedDetachedLauncher : IDetachedLauncher
{
    private readonly IDetachedLauncher _inner;
    private readonly bool _deadEndpointsOnly;

    public GuardedDetachedLauncher(IDetachedLauncher inner, bool deadEndpointsOnly)
    {
        _inner = inner;
        _deadEndpointsOnly = deadEndpointsOnly;
    }

    public bool Start(ProcessSpec spec) =>
        !(_deadEndpointsOnly && !EndpointPolicy.IsDead(spec.EndpointForGuard)) && _inner.Start(spec);
}

/// <summary>
/// Workbook 10.6.3a: guard the upload tool as well as the app. Wraps a runner and refuses to spawn when the endpoint
/// handed to the child is missing or not dead (loopback, localhost, .invalid) while the guard is on. The tests turn it
/// on for every run; a guard test proves it can fail.
/// </summary>
internal sealed class GuardedProcessRunner : IProcessRunner
{
    private readonly IProcessRunner _inner;
    private readonly bool _deadEndpointsOnly;

    public GuardedProcessRunner(IProcessRunner inner, bool deadEndpointsOnly)
    {
        _inner = inner;
        _deadEndpointsOnly = deadEndpointsOnly;
    }

    public Task<ProcessRunResult> RunAsync(ProcessSpec spec, CancellationToken ct)
    {
        if (_deadEndpointsOnly && !EndpointPolicy.IsDead(spec.EndpointForGuard))
        {
            return Task.FromResult(new ProcessRunResult(false, -1));
        }
        return _inner.RunAsync(spec, ct);
    }
}

/// <summary>
/// Spawns the child with an argument LIST (no shell), the credential only in its environment (never on the command
/// line, which any process on the machine can read and MSBuild may print), and its output discarded: the child's text
/// can contain the URL or the token and is not ours to forward.
/// </summary>
internal sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<ProcessRunResult> RunAsync(ProcessSpec spec, CancellationToken ct)
    {
        var info = ProcessStartFactory.Create(spec);

        Process? process;
        try
        {
            process = Process.Start(info);
        }
        catch (Exception e) when (e is Win32Exception || e is InvalidOperationException || e is PlatformNotSupportedException)
        {
            return new ProcessRunResult(false, -1);
        }
        if (process == null)
        {
            return new ProcessRunResult(false, -1);
        }

        using (process)
        {
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.StandardInput.Close();
            // Decided by the process's own exit, not by WaitForExitAsync: that also waits for EOF on the redirected
            // output, which a child the CLI left running can hold open long after the CLI exited. The attempt would
            // then end only in a timeout, with the exit code lost and nothing left in the tree to kill.
            var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            process.Exited += (_, _) => exited.TrySetResult();
            process.EnableRaisingEvents = true;
            if (process.HasExited)
            {
                exited.TrySetResult();
            }
            try
            {
                await exited.Task.WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }
                throw;
            }
            return new ProcessRunResult(true, process.ExitCode);
        }
    }
}

internal static class ProcessStartFactory
{
    public static ProcessStartInfo Create(ProcessSpec spec)
    {
        var info = new ProcessStartInfo(spec.FileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        if (spec.RawArguments != null)
        {
            info.Arguments = spec.RawArguments;
        }
        else
        {
            foreach (var a in spec.Arguments)
            {
                info.ArgumentList.Add(a);
            }
        }
        foreach (var kv in spec.Environment)
        {
            info.Environment[kv.Key] = kv.Value;
        }
        return info;
    }
}

internal sealed class CliUploadTransport : IUploadTransport
{
    private readonly IProcessRunner _runner;
    private readonly CliContract _contract;
    private readonly Uri _endpoint;
    private readonly Secret _token;

    public CliUploadTransport(IProcessRunner runner, CliContract contract, Uri endpoint, Secret token)
    {
        _runner = runner;
        _contract = contract;
        _endpoint = endpoint;
        _token = token;
    }

    public static List<string> BuildArguments(UploadItem item)
    {
        var args = new List<string>(CliContract.FixedArguments) { CliContract.TypeFlag, item.CliType ?? string.Empty, item.Path };
        return args;
    }

    public async Task<AttemptResult> AttemptAsync(UploadItem item, CancellationToken ct)
    {
        if (item.CliType == null || _contract.TokenEnvironmentVariable == null || _contract.EndpointEnvironmentVariable == null)
        {
            return new AttemptResult(AttemptKind.ContractOpen, null, null, "the CLI type or environment variable names are not specified");
        }
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [_contract.TokenEnvironmentVariable] = _token.Reveal(),
            [_contract.EndpointEnvironmentVariable] = _endpoint.ToString().TrimEnd('/'),
        };
        var command = ExecutableResolver.ResolveForCurrentOs(_contract.Executable, BuildArguments(item));
        if (command == null)
        {
            return new AttemptResult(AttemptKind.Permanent, null, null, "the upload CLI is a batch script and an argument cannot be passed to it safely");
        }
        var result = await _runner.RunAsync(new ProcessSpec(command.FileName, command.Arguments, env, _endpoint.ToString(), command.RawArguments), ct).ConfigureAwait(false);
        if (!result.Started)
        {
            return new AttemptResult(AttemptKind.Permanent, null, null, "the upload CLI could not be started");
        }
        // The CLI's exit-code taxonomy is not specified: any non-zero is final (not retried) rather than guessed at.
        return result.ExitCode == 0
            ? AttemptResult.Ok()
            : new AttemptResult(AttemptKind.Permanent, null, null, "the upload CLI exited with code " + result.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
