using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DTool;

/// <summary>
/// Đưa biểu tượng ra hẳn taskbar thay vì nằm trong mũi tên ^, để người dùng không phải tự kéo.
/// Windows 11 nhớ việc này trong registry, và áp dụng ngay khi giá trị thay đổi.
/// </summary>
static class TaskbarCorner
{
    const string Icons = @"Control Panel\NotifyIconSettings", Promoted = "IsPromoted";

    /// <summary>Biểu tượng của DTool có đang nằm hẳn trên taskbar không. Null khi Windows chưa ghi nhận biểu tượng này.</summary>
    public static bool? IsVisible(ushort id) => Open(id, false) is { } key ? Read(key) : null;

    static bool Read(RegistryKey key)
    {
        using (key) return key.GetValue(Promoted) is 1;
    }

    public static void SetVisible(ushort id, bool visible)
    {
        using var key = Open(id, true);
        key?.SetValue(Promoted, visible ? 1 : 0);
    }

    static RegistryKey? Open(ushort id, bool writable)
    {
        using var icons = Registry.CurrentUser.OpenSubKey(Icons);
        foreach (var name in icons?.GetSubKeyNames() ?? [])
        {
            var key = icons!.OpenSubKey(name, writable);
            if (key?.GetValue("UID") is int uid && uid == id && key.GetValue("ExecutablePath") is string path
                && string.Equals(Expand(path), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            {
                return key;
            }

            key?.Dispose();
        }
        return null;
    }

    /// <summary>Windows ghi đường dẫn dạng <c>{mã thư mục}\DTool.exe</c> khi file nằm trong thư mục quen thuộc như Downloads.</summary>
    static string Expand(string path)
    {
        if (!path.StartsWith('{') || path.IndexOf('}') is not (> 0 and var end) || !Guid.TryParse(path[..(end + 1)], out var folder)) return path;
        if (SHGetKnownFolderPath(folder, 0, 0, out var pointer) != 0) return path;
        try { return Marshal.PtrToStringUni(pointer) + path[(end + 1)..]; }
        finally { Marshal.FreeCoTaskMem(pointer); }
    }

    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);
}
