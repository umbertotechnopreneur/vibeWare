// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VibeWare.Licensing;

/// <summary>Protects a trial record with Windows DPAPI in the current user's scope.</summary>
internal static class WindowsTrialProtection
{
    private const uint NoUserInterface = 1;

    /// <param name="data">A bounded plaintext or protected trial record.</param>
    /// <param name="context">Application-specific context shared by MSI and ZIP.</param>
    /// <param name="protect">Whether to protect or verify and decrypt the record.</param>
    /// <exception cref="Win32Exception">Windows could not protect or verify the record.</exception>
    internal static unsafe byte[] Transform(byte[] data, byte[] context, bool protect)
    {
        fixed (byte* input = data, entropy = context)
        {
            var source = new DataBlob { Size = data.Length, Data = (nint)input };
            var extra = new DataBlob { Size = context.Length, Data = (nint)entropy };
            DataBlob result;
            bool ok = protect
                ? CryptProtectData(in source, null, in extra, 0, 0, NoUserInterface, out result)
                : CryptUnprotectData(in source, 0, in extra, 0, 0, NoUserInterface, out result);
            if (!ok) throw new Win32Exception(Marshal.GetLastPInvokeError());

            try { return new ReadOnlySpan<byte>((void*)result.Data, result.Size).ToArray(); }
            finally { LocalFree(result.Data); }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public nint Data;
    }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(in DataBlob input, string? description, in DataBlob entropy,
        nint reserved, nint prompt, uint flags, out DataBlob output);

    [DllImport("crypt32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(in DataBlob input, nint description, in DataBlob entropy,
        nint reserved, nint prompt, uint flags, out DataBlob output);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint LocalFree(nint allocation);
}
