using System.Diagnostics;
using System.Text;
using CpHub.Contracts;
using CpHub.Modules.Judge.Application;
using Microsoft.Extensions.Configuration;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// Local g++ C++17 runner with temp folder isolation, timeout, output cap (1 MB), and process tree kill (spec 8.3).
/// </summary>
internal sealed class LocalProcessRunner(string compilerPath = "g++") : IJudgeRunner
{
    private const int CompileTimeoutMs = 15_000;
    private const int MaxOutputBytes = 1024 * 1024;

    private static readonly string[] WindowsFallbackPaths =
    [
        @"C:\msys64\ucrt64\bin\g++.exe",
        @"C:\msys64\mingw64\bin\g++.exe",
        @"C:\mingw64\bin\g++.exe",
        @"C:\Program Files\mingw-w64\x86_64-8.1.0-posix-seh-rt_v6-rev0\mingw64\bin\g++.exe"
    ];

    private string? _resolvedCompiler;

    public bool IsCompilerAvailable() => ResolveCompiler() is not null;

    private string? ResolveCompiler()
    {
        if (_resolvedCompiler is not null)
            return _resolvedCompiler;

        var candidates = new List<string> { compilerPath };
        if (OperatingSystem.IsWindows())
        {
            candidates.AddRange(WindowsFallbackPaths);

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localAppData))
            {
                candidates.Add(Path.Combine(localAppData, "Microsoft", "WinGet", "Links", "g++.exe"));

                var wingetPkgs = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
                if (Directory.Exists(wingetPkgs))
                {
                    foreach (var dir in Directory.EnumerateDirectories(wingetPkgs, "BrechtSanders.WinLibs*"))
                        candidates.Add(Path.Combine(dir, "mingw64", "bin", "g++.exe"));
                }
            }
        }

        foreach (var candidate in candidates)
        {
            if (TryProbeCompiler(candidate))
            {
                _resolvedCompiler = candidate;
                return candidate;
            }
        }

        return null;
    }

    private static bool TryProbeCompiler(string executable)
    {
        try
        {
            using var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = "--version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            if (!p.Start())
                return false;
            p.WaitForExit(3000);
            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public async Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default)
    {
        var compiler = ResolveCompiler();
        if (compiler is null)
        {
            return new RunResult(
                Verdict.CompilationError,
                string.Empty,
                "Local C++ compiler (g++) was not found. Install MinGW-w64 g++ (see docs/SETUP.md) to compile and run C++ submissions.",
                0);
        }

        var workDir = Path.Combine(Path.GetTempPath(), "cphub-judge", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);

        try
        {
            var sourcePath = Path.Combine(workDir, "main.cpp");
            var binaryPath = Path.Combine(workDir, OperatingSystem.IsWindows() ? "main.exe" : "main");
            await File.WriteAllTextAsync(sourcePath, request.SourceCode, ct);

            var (compiled, compileLog) = await CompileAsync(compiler, workDir, sourcePath, binaryPath, ct);
            if (!compiled)
                return new RunResult(Verdict.CompilationError, string.Empty, compileLog, 0);

            return await ExecuteAsync(compiler, workDir, binaryPath, request.Input, request.TimeLimitMs, ct);
        }
        finally
        {
            TryDelete(workDir);
        }
    }

    private static async Task<(bool Success, string? Log)> CompileAsync(
        string compiler, string workDir, string sourcePath, string binaryPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = compiler,
            Arguments = $"-std=c++17 -O2 \"{sourcePath}\" -o \"{binaryPath}\"",
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        PrependCompilerDirToPath(psi, compiler);

        using var process = new Process { StartInfo = psi };

        process.Start();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(CompileTimeoutMs);

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cts.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(cts.Token);

        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(process);
            return (false, "Compilation timed out.");
        }

        var stderr = await stderrTask;
        var stdout = await stdoutTask;
        var log = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;

        return process.ExitCode == 0
            ? (true, string.IsNullOrWhiteSpace(log) ? null : log.Trim())
            : (false, string.IsNullOrWhiteSpace(log) ? "Compilation failed." : log.Trim());
    }

    private static async Task<RunResult> ExecuteAsync(
        string compiler, string workDir, string binaryPath, string input, int timeLimitMs, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = binaryPath,
            WorkingDirectory = workDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        PrependCompilerDirToPath(psi, compiler);

        using var process = new Process { StartInfo = psi };

        var sw = Stopwatch.StartNew();
        process.Start();

        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Math.Max(100, timeLimitMs));

        var stdoutTask = ReadCappedAsync(process.StandardOutput, MaxOutputBytes, cts.Token);
        var stderrTask = ReadCappedAsync(process.StandardError, 64 * 1024, cts.Token);

        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            TryKill(process);
            return new RunResult(Verdict.TimeLimit, string.Empty, "Time limit exceeded.", (int)sw.ElapsedMilliseconds);
        }

        sw.Stop();
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        var elapsed = (int)sw.ElapsedMilliseconds;

        if (process.ExitCode != 0)
        {
            var err = string.IsNullOrWhiteSpace(stderr)
                ? $"Runtime error (exit code {process.ExitCode})."
                : stderr.Trim();
            return new RunResult(Verdict.RuntimeError, stdout, err, elapsed);
        }

        return new RunResult(Verdict.Accepted, stdout, string.IsNullOrWhiteSpace(stderr) ? null : stderr.Trim(), elapsed);
    }

    private static void PrependCompilerDirToPath(ProcessStartInfo psi, string compiler)
    {
        var dir = Path.GetDirectoryName(compiler);
        if (string.IsNullOrEmpty(dir))
            return;

        var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        psi.Environment["PATH"] = $"{dir}{Path.PathSeparator}{currentPath}";
    }

    private static async Task<string> ReadCappedAsync(StreamReader reader, int maxChars, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var buffer = new char[4096];
        while (sb.Length < maxChars)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, maxChars - sb.Length)), ct);
            if (read == 0)
                break;
            sb.Append(buffer, 0, read);
        }
        return sb.ToString();
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // best effort
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // best effort
        }
    }
}

/// <summary>
/// Fake runner used only when Modules:Judge:UseFake=true (spec section 10.3).
/// Does not silently accept arbitrary code; validates C++ structure and produces empty stdout unless real g++ runs.
/// </summary>
internal sealed class FakeJudgeRunner : IJudgeRunner
{
    private const string FakeModeNotice =
        "Simulated runner is active (Modules:Judge:UseFake=true or g++ missing). Install MinGW-w64 g++ and set Modules:Judge:UseFake=false to execute real C++ code.";

    public Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default)
    {
        var compileError = ValidateBasicCpp(request.SourceCode);
        if (compileError is not null)
            return Task.FromResult(new RunResult(Verdict.CompilationError, string.Empty, compileError, 0));

        if (request.SourceCode.Contains("while (true)", StringComparison.Ordinal) ||
            request.SourceCode.Contains("while(true)", StringComparison.Ordinal) ||
            request.SourceCode.Contains("for (;;)", StringComparison.Ordinal) ||
            request.SourceCode.Contains("for(;;)", StringComparison.Ordinal))
        {
            return Task.FromResult(new RunResult(Verdict.TimeLimit, string.Empty, "Time limit exceeded (simulated).", request.TimeLimitMs));
        }

        if (request.SourceCode.Contains("// RE", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new RunResult(Verdict.RuntimeError, string.Empty, "Simulated runtime error.", 9));

        if (request.SourceCode.Contains("// WA", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new RunResult(Verdict.WrongAnswer, string.Empty, FakeModeNotice, 11));

        return Task.FromResult(new RunResult(Verdict.Accepted, string.Empty, FakeModeNotice, 12));
    }

    private static string? ValidateBasicCpp(string sourceCode)
    {
        if (string.IsNullOrWhiteSpace(sourceCode))
            return "error: source code is empty.";

        if (!sourceCode.Contains("main", StringComparison.Ordinal))
            return "error: undefined reference to `main'";

        var braces = 0;
        var parens = 0;
        foreach (var c in sourceCode)
        {
            if (c == '{') braces++;
            else if (c == '}') braces--;
            else if (c == '(') parens++;
            else if (c == ')') parens--;

            if (braces < 0) return "error: extraneous '}'";
            if (parens < 0) return "error: extraneous ')'";
        }

        if (braces != 0) return "error: expected '}' at end of input";
        if (parens != 0) return "error: expected ')' before end of input";

        return null;
    }
}

/// <summary>
/// Selects LocalProcessRunner when Modules:Judge:UseFake=false and g++ exists, else FakeJudgeRunner.
/// </summary>
internal sealed class ConfigurableJudgeRunner : IJudgeRunner, IJudgeRunnerStatus
{
    private readonly IJudgeRunner _inner;

    public bool IsSimulated { get; }

    public ConfigurableJudgeRunner(IConfiguration config)
    {
        var useFake = config.GetValue("Modules:Judge:UseFake", true);
        var compiler = config["Judge:CompilerPath"] ?? "g++";
        var local = new LocalProcessRunner(compiler);

        if (!useFake)
        {
            _inner = local;
            IsSimulated = !local.IsCompilerAvailable();
        }
        else if (local.IsCompilerAvailable())
        {
            _inner = local;
            IsSimulated = false;
        }
        else
        {
            _inner = new FakeJudgeRunner();
            IsSimulated = true;
        }
    }

    public Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default)
        => _inner.CompileAndRunAsync(request, ct);
}
