using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace TextForms.Runner.Tests;

public sealed class LegacyApisTests
{
    [Fact]
    public void RewritesOnlyCachedCopyAndPreservesAllMutexSecurityArguments()
    {
        string root = FindRoot();
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string original = Path.Combine(root, "samples", "PlainWinForms", "bin", configuration, "net48", "PlainWinForms.exe");
        byte[] before = SHA256.HashData(File.ReadAllBytes(original));
        string cache = Path.Combine(Path.GetTempPath(), "TextForms-legacy-api-test-" + Guid.NewGuid());
        try
        {
            string adapted = LegacyApis.Prepare(original, cache);
            Assert.NotEqual(original, adapted);
            Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(original)));
            using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(adapted);
            Instruction call = Assert.Single(assembly.MainModule.Types.SelectMany(type => type.Methods)
                .Where(method => method.HasBody).SelectMany(method => method.Body.Instructions),
                instruction => instruction.Operand is MethodReference reference
                    && reference.DeclaringType.FullName == "System.Threading.MutexAcl" && reference.Name == "Create");
            Assert.Equal(OpCodes.Call, call.OpCode);
            var factory = (MethodReference)call.Operand;
            Assert.False(factory.HasThis);
            Assert.Equal("System.Threading.Mutex", factory.ReturnType.FullName);
            Assert.Equal(new[] { "System.Boolean", "System.String", "System.Boolean&", "System.Security.AccessControl.MutexSecurity" },
                factory.Parameters.Select(parameter => parameter.ParameterType.FullName));
            Assert.Equal(new Version(8, 0, 0, 0), ((AssemblyNameReference)factory.DeclaringType.Scope).Version);
            TypeReference[] memoryTypes = assembly.MainModule.GetTypeReferences().Where(reference =>
                reference.FullName is "System.Security.Cryptography.ProtectedMemory" or "System.Security.Cryptography.MemoryProtectionScope").ToArray();
            Assert.Equal(2, memoryTypes.Length);
            Assert.All(memoryTypes, reference => Assert.Equal("TextForms.Compatibility", ((AssemblyNameReference)reference.Scope).Name));
            Assert.Equal(adapted, LegacyApis.Prepare(original, cache));
        }
        finally
        {
            string full = Path.GetFullPath(cache);
            Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), full, StringComparison.OrdinalIgnoreCase);
            if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
        }
    }

    [Fact]
    public void LeavesAssembliesWithoutLegacyCallUnchanged()
    {
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string original = Path.Combine(FindRoot(), "samples", "PlainWinForms", "bin", configuration, "net8.0-windows", "PlainWinForms.dll");
        Assert.Equal(original, LegacyApis.Prepare(original));
    }

    private static string FindRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "TextForms.slnx"))) return directory.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }
}
