using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace TextForms.Runner.Tests;

public sealed class ProtectedMemoryTests
{
    [Theory]
    [InlineData(MemoryProtectionScope.SameProcess)]
    [InlineData(MemoryProtectionScope.CrossProcess)]
    [InlineData(MemoryProtectionScope.SameLogon)]
    public void EncryptsInPlaceAndRoundTrips(MemoryProtectionScope scope)
    {
        byte[] original = Enumerable.Range(0, 48).Select(value => (byte)value).ToArray();
        byte[] data = (byte[])original.Clone();
        ProtectedMemory.Protect(data, scope);
        Assert.False(data.SequenceEqual(original));
        ProtectedMemory.Unprotect(data, scope);
        Assert.Equal(original, data);
    }

    [Theory]
    [InlineData(MemoryProtectionScope.CrossProcess, true)]
    [InlineData(MemoryProtectionScope.CrossProcess, false)]
    [InlineData(MemoryProtectionScope.SameLogon, true)]
    [InlineData(MemoryProtectionScope.SameLogon, false)]
    public async Task InteroperatesWithOriginalFrameworkImplementation(MemoryProtectionScope scope, bool frameworkEncrypts)
    {
        byte[] original = Enumerable.Range(0, 32).Select(value => (byte)(value + 7)).ToArray();
        byte[] result;
        if (frameworkEncrypts)
        {
            var transformed = await FrameworkTransform(original, scope, encrypt: true);
            Assert.True(transformed.Exit == 0, transformed.Error);
            result = Convert.FromBase64String(transformed.Output.Trim());
            Assert.False(result.SequenceEqual(original));
            ProtectedMemory.Unprotect(result, scope);
        }
        else
        {
            byte[] encrypted = (byte[])original.Clone();
            ProtectedMemory.Protect(encrypted, scope);
            Assert.False(encrypted.SequenceEqual(original));
            var transformed = await FrameworkTransform(encrypted, scope, encrypt: false);
            Assert.True(transformed.Exit == 0, transformed.Error);
            result = Convert.FromBase64String(transformed.Output.Trim());
        }
        Assert.Equal(original, result);
    }

    [Fact]
    public async Task SameProcessProtectionCannotBeReadByAnotherProcess()
    {
        byte[] original = Enumerable.Range(0, 32).Select(value => (byte)(value + 17)).ToArray();
        byte[] encrypted = (byte[])original.Clone();
        ProtectedMemory.Protect(encrypted, MemoryProtectionScope.SameProcess);
        var transformed = await FrameworkTransform(encrypted, MemoryProtectionScope.SameProcess, encrypt: false);
        Assert.True(transformed.Exit != 0 || !Convert.FromBase64String(transformed.Output.Trim()).SequenceEqual(original));
        ProtectedMemory.Unprotect(encrypted, MemoryProtectionScope.SameProcess);
        Assert.Equal(original, encrypted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(17)]
    public void RejectsInvalidBlockLengthsWithoutChangingData(int length)
    {
        byte[] data = new byte[length];
        Assert.Throws<CryptographicException>(() => ProtectedMemory.Protect(data, MemoryProtectionScope.SameProcess));
        Assert.Throws<CryptographicException>(() => ProtectedMemory.Unprotect(data, MemoryProtectionScope.SameProcess));
        Assert.Equal(new byte[length], data);
    }

    [Fact]
    public void RejectsNullAndInvalidScope()
    {
        Assert.Equal("userData", Assert.Throws<ArgumentNullException>(() => ProtectedMemory.Protect(null!, 0)).ParamName);
        Assert.Equal("encryptedData", Assert.Throws<ArgumentNullException>(() => ProtectedMemory.Unprotect(null!, 0)).ParamName);
        Assert.Throws<ArgumentException>(() => ProtectedMemory.Protect(new byte[16], (MemoryProtectionScope)3));
        Assert.Throws<ArgumentException>(() => ProtectedMemory.Unprotect(new byte[16], (MemoryProtectionScope)(-1)));
    }

    private static async Task<(int Exit, string Output, string Error)> FrameworkTransform(byte[] data, MemoryProtectionScope scope, bool encrypt)
    {
        string operation = encrypt ? "Protect" : "Unprotect";
        string script = $"$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.Security; "
            + $"$data=[Convert]::FromBase64String('{Convert.ToBase64String(data)}'); "
            + $"[System.Security.Cryptography.ProtectedMemory]::{operation}($data,[System.Security.Cryptography.MemoryProtectionScope]::{scope}); "
            + "[Convert]::ToBase64String($data)";
        var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) })
            start.ArgumentList.Add(argument);
        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw;
        }
        return (process.ExitCode, await output, await error);
    }
}
