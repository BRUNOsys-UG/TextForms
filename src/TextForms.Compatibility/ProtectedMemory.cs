using System.Runtime.InteropServices;

namespace System.Security.Cryptography;

/// <summary>The original .NET Framework scopes, mapped to the same Windows flags.</summary>
public enum MemoryProtectionScope
{
    SameProcess = 0,
    CrossProcess = 1,
    SameLogon = 2,
}

/// <summary>
/// Compatibility facade for the removed Framework API. Uses the same Windows memory
/// protection functions as .NET Framework, in place on the supplied byte array.
/// </summary>
public static class ProtectedMemory
{
    public static void Protect(byte[] userData, MemoryProtectionScope scope) =>
        Transform(userData, scope, protect: true, nameof(userData));

    public static void Unprotect(byte[] encryptedData, MemoryProtectionScope scope) =>
        Transform(encryptedData, scope, protect: false, nameof(encryptedData));

    private static void Transform(byte[]? data, MemoryProtectionScope scope, bool protect, string parameter)
    {
        if (data is null) throw new ArgumentNullException(parameter);
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("ProtectedMemory requires Windows.");
        if (scope is not (MemoryProtectionScope.SameProcess or MemoryProtectionScope.CrossProcess or MemoryProtectionScope.SameLogon))
            throw new ArgumentException("Invalid memory protection scope.", nameof(scope));
        if (data.Length == 0 || data.Length % 16 != 0)
            throw new CryptographicException("The memory length must be a positive multiple of 16 bytes.");

        GCHandle pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            int status = protect
                ? SystemFunction040(pinned.AddrOfPinnedObject(), (uint)data.Length, (uint)scope)
                : SystemFunction041(pinned.AddrOfPinnedObject(), (uint)data.Length, (uint)scope);
            if (status < 0) throw new CryptographicException(unchecked((int)LsaNtStatusToWinError(status)));
        }
        finally { pinned.Free(); }
    }

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int SystemFunction040(IntPtr memory, uint length, uint scope);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int SystemFunction041(IntPtr memory, uint length, uint scope);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern uint LsaNtStatusToWinError(int status);
}
