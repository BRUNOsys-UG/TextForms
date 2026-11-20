using System.Diagnostics;
using System.Reflection.PortableExecutable;
using Xunit;

namespace TextForms.Runner.Tests;

public sealed class RunnerTests
{
    private static string Root
    {
        get
        {
            for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "TextForms.slnx"))) return directory.FullName;
            throw new InvalidOperationException("Repository root not found.");
        }
    }

    private static string Configuration => new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;

    [Theory]
    [InlineData("net48", "exe", "")]
    [InlineData("net48", "exe", "--context")]
    [InlineData("net48", "exe", "--no-main-form")]
    [InlineData("net48", "exe", "--runtime8")]
    [InlineData("net8.0-windows", "exe", "")]
    [InlineData("net8.0-windows", "dll", "--context")]
    [InlineData("net8.0-windows", "dll", "--no-main-form")]
    [InlineData("net10.0-windows", "exe", "")]
    [InlineData("net10.0-windows", "dll", "--context")]
    [InlineData("net10.0-windows", "dll", "--no-main-form")]
    public async Task UnmodifiedWinFormsApplicationRunsWithoutNativeWindows(string framework, string extension, string mode)
    {
        string temporary = Path.Combine(Path.GetTempPath(), "TextForms runner " + Guid.NewGuid());
        Directory.CreateDirectory(temporary);
        try
        {
            string script = Path.Combine(temporary, "input.json");
            string result = Path.Combine(temporary, "result.txt");
            string capture = Path.Combine(temporary, "capture.txt");
            await File.WriteAllTextAsync(script, """
                [{"text":"Ada"},{"key":"Tab"},{"key":"Enter"},{"key":"Escape"}]
                """);
            string target = Path.Combine(Root, "samples", "PlainWinForms", "bin", Configuration, framework, "PlainWinForms." + extension);
            var run = await RunWithRollForward(mode == "--runtime8" ? "LatestPatch" : null,
                "--input-script", script, "--capture", capture, target, "--", "--result", result, mode, "an argument with spaces");
            Assert.True(run.ExitCode == 17, $"Exit {run.ExitCode}\n{run.Output}\n{run.Error}");
            string data = await File.ReadAllTextAsync(result);
            Assert.Contains("Hello, Ada!", data);
            Assert.Contains("NativeHandle=False", data);
            Assert.Contains("Apartment=STA", data);
            Assert.Contains("an argument with spaces", data);
            Assert.Contains("BaseDirectory=" + Path.GetDirectoryName(target) + Path.DirectorySeparatorChar, data);
            if (framework != "net48") Assert.Contains("CommandLine=" + Path.ChangeExtension(target, ".dll") + "|--result|", data);
            else Assert.Contains("PlainWinForms.exe|--result|", data);
            Assert.Contains("Plain WinForms", await File.ReadAllTextAsync(capture));
            if (mode == "--runtime8") Assert.Contains("RuntimeMajor=8", data);
            if (mode == "--context")
            {
                Assert.Contains("ContextClosed=True", data);
                Assert.Contains("ThreadExit=True", data);
            }
            if (framework == "net48")
            {
                Assert.Contains("compatibility mode", run.Error);
                Assert.Contains("LegacyImagesLoaded=True", data);
                Assert.Contains("LayoutResourcesLoaded=True", data);
                Assert.Contains("UnsupportedResourcesRejected=True", data);
                Assert.Contains("UnsafeBinaryFormatter=False", data);
                Assert.Contains("LegacyMutexCreated=True", data);
                Assert.Contains("LegacyMutexAclPreserved=True", data);
                Assert.Contains("LegacyProtectedMemoryRoundTrip=True", data);
            }
        }
        finally { Directory.Delete(temporary, recursive: true); }
    }

    [Fact]
    public async Task MissingTargetFailsWithUsefulError()
    {
        var run = await Run(Path.Combine(Root, "missing-application.exe"));
        Assert.Equal(1, run.ExitCode);
        Assert.Contains("Application not found", run.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TargetDetectsRequired32BitArchitecture(bool requires32Bit)
    {
        string temporary = Path.Combine(Path.GetTempPath(), "TextForms-architecture-" + Guid.NewGuid() + ".exe");
        try
        {
            File.Copy(Path.Combine(Root, "samples", "PlainWinForms", "bin", Configuration, "net48", "PlainWinForms.exe"), temporary);
            int offset;
            CorFlags flags;
            using (var stream = File.OpenRead(temporary))
            using (var pe = new PEReader(stream))
            {
                offset = pe.PEHeaders.CorHeaderStartOffset + 16;
                flags = pe.PEHeaders.CorHeader!.Flags;
            }
            flags = requires32Bit ? flags | CorFlags.Requires32Bit : flags & ~CorFlags.Requires32Bit;
            using (var stream = File.OpenWrite(temporary))
            {
                stream.Position = offset;
                stream.Write(BitConverter.GetBytes((uint)flags));
            }
            RunnerTarget target = RunnerTarget.Resolve(temporary, Root);
            Assert.Equal(requires32Bit, target.Requires32Bit);
        }
        finally { File.Delete(temporary); }
    }

    private static Task<(int ExitCode, string Output, string Error)> Run(params string[] args) => RunWithRollForward(null, args);

    private static async Task<(int ExitCode, string Output, string Error)> RunWithRollForward(string? rollForward, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        if (rollForward is not null) start.Environment["DOTNET_ROLL_FORWARD"] = rollForward;
        start.ArgumentList.Add(Path.Combine(Root, "src", "TextForms.Runner", "bin", Configuration, "net8.0-windows", "TextForms.Runner.dll"));
        foreach (string argument in args) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new Xunit.Sdk.XunitException($"Runner timed out.\n{await output}\n{await error}");
        }
        return (process.ExitCode, await output, await error);
    }
}
