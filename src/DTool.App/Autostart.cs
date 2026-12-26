using Microsoft.Win32;

namespace DTool;

/// <summary>Khởi động cùng Windows, chỉ cho người dùng hiện tại nên không cần quyền quản trị.</summary>
static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "DTool";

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

    /// <summary>Sửa đường dẫn nếu người dùng đã chuyển DTool.exe sang chỗ khác.</summary>
    public static void RefreshPath()
    {
        if (Enabled) Enabled = true;
    }
}
