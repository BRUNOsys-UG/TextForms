using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace TextForms.Runner;

/// <summary>Adapts exact legacy API signatures in a private copy, preserving native security operations.</summary>
internal static class LegacyApis
{
    internal static string Prepare(string path, string? cacheRoot = null)
    {
        using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        bool changed = false;
        foreach (ModuleDefinition module in assembly.Modules)
        {
            foreach (TypeReference reference in module.GetTypeReferences())
            {
                if (reference.Scope is not AssemblyNameReference { Name: "System.Security" }
                    || reference.FullName is not ("System.Security.Cryptography.ProtectedMemory" or "System.Security.Cryptography.MemoryProtectionScope")) continue;
                AssemblyNameReference? scope = module.AssemblyReferences.FirstOrDefault(item => item.Name == "TextForms.Compatibility");
                if (scope is null)
                {
                    scope = new AssemblyNameReference("TextForms.Compatibility", new Version(1, 0, 0, 0));
                    module.AssemblyReferences.Add(scope);
                }
                reference.Scope = scope;
                changed = true;
            }
            foreach (TypeDefinition type in Types(module.Types))
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    foreach (Instruction instruction in method.Body.Instructions)
                    {
                        if (instruction.OpCode != OpCodes.Newobj || instruction.Operand is not MethodReference constructor
                            || constructor.Name != ".ctor" || constructor.DeclaringType.FullName != "System.Threading.Mutex"
                            || constructor.DeclaringType.Scope is not AssemblyNameReference { Name: "mscorlib" }
                            || !constructor.Parameters.Select(parameter => parameter.ParameterType.FullName).SequenceEqual(new[]
                            {
                        "System.Boolean", "System.String", "System.Boolean&", "System.Security.AccessControl.MutexSecurity",
                            })) continue;

                        AssemblyNameReference? scope = module.AssemblyReferences.FirstOrDefault(reference => reference.Name == "System.Threading.AccessControl");
                        if (scope is null)
                        {
                            scope = new AssemblyNameReference("System.Threading.AccessControl", new Version(8, 0, 0, 0))
                            {
                                PublicKeyToken = Convert.FromHexString("CC7B13FFCD2DDD51"),
                            };
                            module.AssemblyReferences.Add(scope);
                        }
                        var factory = new MethodReference("Create", constructor.DeclaringType,
                            new TypeReference("System.Threading", "MutexAcl", module, scope))
                        { HasThis = false };
                        foreach (ParameterDefinition parameter in constructor.Parameters)
                            factory.Parameters.Add(new ParameterDefinition(parameter.ParameterType));
                        instruction.OpCode = OpCodes.Call;
                        instruction.Operand = factory;
                        changed = true;
                    }
                }
        }
        if (!changed) return path;
        using var stream = File.OpenRead(path);
        string digest = Convert.ToHexString(SHA256.HashData(stream));
        string root = cacheRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TextForms", "Runner", "LegacyApis");
        string directory = DotNetBundle.ExtractionPath(root, "v2-" + digest);
        Directory.CreateDirectory(directory);
        string output = DotNetBundle.ExtractionPath(directory, Path.GetFileName(path));
        if (!File.Exists(output))
        {
            string temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            assembly.Write(temporary);
            try { File.Move(temporary, output); }
            catch (IOException) when (File.Exists(output)) { File.Delete(temporary); }
        }
        return output;
    }

    private static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
    {
        foreach (TypeDefinition type in types)
        {
            yield return type;
            foreach (TypeDefinition nested in Types(type.NestedTypes)) yield return nested;
        }
    }
}
