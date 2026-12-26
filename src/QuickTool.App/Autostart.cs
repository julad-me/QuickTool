using Microsoft.Win32;

namespace QuickTool;

/// <summary>Khởi động cùng Windows, chỉ cho người dùng hiện tại nên không cần quyền quản trị.</summary>
static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "QuickTool";

    static string Command => $"\"{Environment.ProcessPath}\" {StartOptions.BackgroundArgument}";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(ValueName, Command);
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>Thay mục của app khi còn mang tên cũ, nếu người dùng đã bật.</summary>
    public static void TakeOver(string oldName)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (key.GetValue(oldName) is null) return;
        key.DeleteValue(oldName);
        Enabled = true;
    }

    /// <summary>Sửa đường dẫn nếu người dùng đã chuyển QuickTool.exe sang chỗ khác.</summary>
    public static void RefreshPath()
    {
        if (Enabled) Enabled = true;
    }
}
