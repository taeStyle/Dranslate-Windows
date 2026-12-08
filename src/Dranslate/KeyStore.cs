// Gemini 키 보관. Windows 자격 증명 관리자(일반 자격 증명 "Dranslate/gemini")에만 둔다.
using System.Runtime.InteropServices;
using System.Text;
using static Dranslate.Native;

namespace Dranslate;

internal static class KeyStore
{
    private const string Target = "Dranslate/gemini";

    public static string? Get()
    {
        if (!CredRead(Target, CRED_TYPE_GENERIC, 0, out var p)) return null;
        try
        {
            var c = Marshal.PtrToStructure<CREDENTIAL>(p);
            if (c.CredentialBlob == IntPtr.Zero || c.CredentialBlobSize == 0) return null;
            var bytes = new byte[c.CredentialBlobSize];
            Marshal.Copy(c.CredentialBlob, bytes, 0, bytes.Length);
            var s = Encoding.UTF8.GetString(bytes);
            return s.Length == 0 ? null : s;
        }
        finally { CredFree(p); }
    }

    public static bool Has => Get() != null;

    /// <summary>값이 비어 있으면 지운다.</summary>
    public static void Set(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            CredDelete(Target, CRED_TYPE_GENERIC, 0);
            return;
        }
        var bytes = Encoding.UTF8.GetBytes(value);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var c = new CREDENTIAL
            {
                Type = CRED_TYPE_GENERIC,
                TargetName = Target,
                UserName = "Gemini API key",
                Comment = "Dranslate",
                CredentialBlob = blob,
                CredentialBlobSize = (uint)bytes.Length,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
            };
            if (!CredWrite(ref c, 0)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            // 메모리에 남지 않게 지운 뒤 돌려준다
            Marshal.Copy(new byte[bytes.Length], 0, blob, bytes.Length);
            Marshal.FreeHGlobal(blob);
        }
    }
}
