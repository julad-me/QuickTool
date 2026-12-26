using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace QuickTool;

/// <summary>
/// Đưa biểu tượng ra hẳn taskbar thay vì nằm trong mũi tên ^, để người dùng không phải tự kéo.
/// Windows 11 nhớ việc này trong registry, và áp dụng ngay khi giá trị thay đổi.
/// </summary>
static class TaskbarCorner
{
    const string Icons = @"Control Panel\NotifyIconSettings", Promoted = "IsPromoted";

    /// <summary>Biểu tượng của QuickTool có đang nằm hẳn trên taskbar không. Null khi Windows chưa ghi nhận biểu tượng này.</summary>
    public static bool? IsVisible(ushort id)
    {
        using var key = OpenMine(id, false);
        return key is null ? null : IsPromoted(key);
    }

    public static void SetVisible(ushort id, bool visible)
    {
        using var key = OpenMine(id, true);
        key?.SetValue(Promoted, visible ? 1 : 0);
    }

    /// <summary>Biểu tượng này có từng nằm hẳn trên taskbar khi file chạy còn mang tên <paramref name="exeName"/> không, dù ở thư mục nào.</summary>
    public static bool WasVisible(ushort id, string exeName)
    {
        using var key = Open(id, false, (path, record) => IsPromoted(record) && path.EndsWith('\\' + exeName, StringComparison.OrdinalIgnoreCase));
        return key is not null;
    }

    static bool IsPromoted(RegistryKey key) => key.GetValue(Promoted) is 1;

    static RegistryKey? OpenMine(ushort id, bool writable) =>
        Open(id, writable, (path, _) => string.Equals(Expand(path), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase));

    static RegistryKey? Open(ushort id, bool writable, Func<string, RegistryKey, bool> isWanted)
    {
        using var icons = Registry.CurrentUser.OpenSubKey(Icons);
        foreach (var name in icons?.GetSubKeyNames() ?? [])
        {
            var key = icons!.OpenSubKey(name, writable);
            if (key?.GetValue("UID") is int uid && uid == id && key.GetValue("ExecutablePath") is string path && isWanted(path, key)) return key;
            key?.Dispose();
        }
        return null;
    }

    /// <summary>Windows ghi đường dẫn dạng <c>{mã thư mục}\QuickTool.exe</c> khi file nằm trong thư mục quen thuộc như Downloads.</summary>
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
