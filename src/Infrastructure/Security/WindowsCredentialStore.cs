using System.ComponentModel;
using System.Runtime.InteropServices;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Security;

public sealed class WindowsCredentialStore : IProviderCredentialStore
{
    private const uint CredentialTypeGeneric = 1;
    private const uint CredentialPersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;
    private const int MaximumTargetNameLength = 337;
    private const int MaximumCredentialBlobBytes = 2_560;

    public bool Contains(string credentialReference)
    {
        EnsureWindows();
        ValidateCredentialReference(credentialReference);

        if (!CredReadW(
                credentialReference,
                CredentialTypeGeneric,
                0,
                out var credentialPointer))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == ErrorNotFound)
            {
                return false;
            }

            throw CreateWin32Exception(
                error,
                "Windows Credential Manager could not read the credential.");
        }

        CredFree(credentialPointer);
        return true;
    }

    public string? Read(string credentialReference)
    {
        EnsureWindows();
        ValidateCredentialReference(credentialReference);

        if (!CredReadW(
                credentialReference,
                CredentialTypeGeneric,
                0,
                out var credentialPointer))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == ErrorNotFound)
            {
                return null;
            }

            throw CreateWin32Exception(
                error,
                "Windows Credential Manager could not read the credential.");
        }

        try
        {
            var credential =
                Marshal.PtrToStructure<NativeCredential>(credentialPointer);
            if (
                credential.CredentialBlob == IntPtr.Zero ||
                credential.CredentialBlobSize == 0
            )
            {
                return string.Empty;
            }

            if (
                credential.CredentialBlobSize >
                MaximumCredentialBlobBytes
            )
            {
                throw new InvalidDataException(
                    "The stored credential exceeds the supported size.");
            }

            return Marshal.PtrToStringUni(
                credential.CredentialBlob,
                checked((int)credential.CredentialBlobSize / sizeof(char)));
        }
        finally
        {
            CredFree(credentialPointer);
        }
    }

    public void Write(
        string credentialReference,
        string secret)
    {
        EnsureWindows();
        ValidateCredentialReference(credentialReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        var credentialBytes =
            System.Text.Encoding.Unicode.GetBytes(secret);
        if (credentialBytes.Length > MaximumCredentialBlobBytes)
        {
            Array.Clear(credentialBytes);
            throw new ArgumentOutOfRangeException(
                nameof(secret),
                "The credential exceeds the Windows Credential Manager limit.");
        }

        var credentialBlob = IntPtr.Zero;
        try
        {
            credentialBlob = Marshal.AllocHGlobal(credentialBytes.Length);
            Marshal.Copy(
                credentialBytes,
                0,
                credentialBlob,
                credentialBytes.Length);

            var credential = new NativeCredential
            {
                Type = CredentialTypeGeneric,
                TargetName = credentialReference,
                CredentialBlobSize =
                    checked((uint)credentialBytes.Length),
                CredentialBlob = credentialBlob,
                Persist = CredentialPersistLocalMachine,
                UserName = "DesktopPet",
            };

            if (!CredWriteW(ref credential, 0))
            {
                throw CreateWin32Exception(
                    Marshal.GetLastWin32Error(),
                    "Windows Credential Manager could not save the credential.");
            }
        }
        finally
        {
            Array.Clear(credentialBytes);
            if (credentialBlob != IntPtr.Zero)
            {
                for (var index = 0; index < credentialBytes.Length; index++)
                {
                    Marshal.WriteByte(credentialBlob, index, 0);
                }

                Marshal.FreeHGlobal(credentialBlob);
            }
        }
    }

    public bool Delete(string credentialReference)
    {
        EnsureWindows();
        ValidateCredentialReference(credentialReference);

        if (CredDeleteW(
                credentialReference,
                CredentialTypeGeneric,
                0))
        {
            return true;
        }

        var error = Marshal.GetLastWin32Error();
        if (error == ErrorNotFound)
        {
            return false;
        }

        throw CreateWin32Exception(
            error,
            "Windows Credential Manager could not delete the credential.");
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Windows Credential Manager is only available on Windows.");
        }
    }

    private static void ValidateCredentialReference(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (
            value.Length > MaximumTargetNameLength ||
            value.Any(char.IsControl)
        )
        {
            throw new ArgumentException(
                "The credential reference is invalid.",
                nameof(value));
        }
    }

    private static Win32Exception CreateWin32Exception(
        int error,
        string safeMessage)
    {
        return new Win32Exception(error, safeMessage);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string TargetName;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? Comment;

        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? TargetAlias;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string UserName;
    }

    [DllImport(
        "advapi32.dll",
        EntryPoint = "CredWriteW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWriteW(
        ref NativeCredential credential,
        uint flags);

    [DllImport(
        "advapi32.dll",
        EntryPoint = "CredReadW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredReadW(
        string target,
        uint type,
        uint flags,
        out IntPtr credential);

    [DllImport(
        "advapi32.dll",
        EntryPoint = "CredDeleteW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDeleteW(
        string target,
        uint type,
        uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredFree")]
    private static extern void CredFree(IntPtr credential);
}
