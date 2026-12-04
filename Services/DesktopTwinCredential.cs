using System.Runtime.InteropServices;
using System.Text;

namespace DesktopClone.Services;

/// <summary>
/// 桌面分身自动登录凭据：保存在 Windows 凭据管理器（通用凭据），不写入 settings.json。
/// 目标名固定为本机分身专用，避免与普通 RDP 凭据互相干扰。
/// </summary>
internal static class DesktopTwinCredential
{
    private const string CredentialTarget = "DesktopClone/DesktopTwin/localhost";
    private const int CredTypeGeneric = 1;
    private const int CredPersistLocalMachine = 2;
    private const int ErrorNotFound = 1168;

    /// <summary>读取已保存的账号（不含密码）。返回 null 表示尚未保存。</summary>
    public static string? GetSavedAccount()
    {
        try
        {
            var entry = CredRead(CredentialTarget, CredTypeGeneric, 0, out var pointer);
            if (!entry || pointer == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var credential = Marshal.PtrToStructure<CREDENTIAL>(pointer);
                return credential.UserName;
            }
            finally
            {
                CredFree(pointer);
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("无法访问 Windows 凭据服务。", exception);
        }
    }

    /// <summary>读取账号和明文密码。凭据损坏时返回 false。</summary>
    public static bool TryGetCredentials(out string account, out string password)
    {
        account = string.Empty;
        password = string.Empty;

        try
        {
            var found = CredRead(CredentialTarget, CredTypeGeneric, 0, out var pointer);
            if (!found || pointer == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                var credential = Marshal.PtrToStructure<CREDENTIAL>(pointer);
                account = credential.UserName ?? string.Empty;
                if (credential.CredentialBlobSize > 0 && credential.CredentialBlob != IntPtr.Zero)
                {
                    var blob = new byte[credential.CredentialBlobSize];
                    Marshal.Copy(credential.CredentialBlob, blob, 0, blob.Length);
                    password = Encoding.Unicode.GetString(blob);
                }
            }
            finally
            {
                CredFree(pointer);
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new InvalidOperationException("无法访问 Windows 凭据服务。", exception);
        }

        return !string.IsNullOrWhiteSpace(account) && password.Length > 0;
    }

    /// <summary>保存账号密码；密码以 UTF-16 写入凭据管理器。</summary>
    public static void Save(string account, string password)
    {
        if (string.IsNullOrWhiteSpace(account) || account.Contains('\0'))
        {
            throw new ArgumentException("请填写有效的 Windows 账户名。", nameof(account));
        }

        if (string.IsNullOrEmpty(password) || password.Contains('\0'))
        {
            throw new ArgumentException("请输入 Windows 账户密码。", nameof(password));
        }

        var blob = Encoding.Unicode.GetBytes(password);
        var credential = new CREDENTIAL
        {
            Type = CredTypeGeneric,
            Flags = 0,
            TargetName = CredentialTarget,
            UserName = account,
            CredentialBlob = Marshal.AllocHGlobal(blob.Length),
            CredentialBlobSize = (uint)blob.Length,
            Persist = CredPersistLocalMachine,
            AttributeCount = 0
        };

        try
        {
            Marshal.Copy(blob, 0, credential.CredentialBlob, blob.Length);
            if (!CredWrite(ref credential, 0))
            {
                throw new InvalidOperationException(
                    $"保存凭据失败（Windows 错误码 {Marshal.GetLastWin32Error()}）。");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(credential.CredentialBlob);
        }
    }

    /// <summary>删除已保存的凭据；不存在时静默成功。</summary>
    public static void Delete()
    {
        if (!CredDelete(CredentialTarget, CredTypeGeneric, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != ErrorNotFound)
            {
                throw new InvalidOperationException($"删除凭据失败（Windows 错误码 {error}）。");
            }
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite([In] ref CREDENTIAL credential, uint flags);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(
        string targetName,
        int type,
        uint flags,
        out IntPtr credential);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string targetName, int type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string? TargetName;
        public string? Comment;
        public long LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }
}
