using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace QuickTool;

/// <summary>Nền tối, hiệu ứng trong suốt, hiệu ứng động và taskbar.</summary>
static class Look
{
    const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static IEnumerable<Setting> Read()
    {
        yield return new Setting("look.dark", "Nền tối", SettingKind.Toggle, SettingGroup.Look, "\uE793", value =>
        {
            var light = value == Setting.On ? 0 : 1;
            WritePersonalize("SystemUsesLightTheme", light);
            WritePersonalize("AppsUseLightTheme", light);
        })
        {
            Value = ReadPersonalize("AppsUseLightTheme") ? Setting.Off : Setting.On,
            Page = "ms-settings:colors",
        };
        yield return new Setting("look.transparency", "Nền trong suốt", SettingKind.Toggle, SettingGroup.Look, "\uE81E",
            value => WritePersonalize("EnableTransparency", value == Setting.On ? 1 : 0))
        {
            Value = ReadPersonalize("EnableTransparency") ? Setting.On : Setting.Off,
            Extra = true,
            Page = "ms-settings:colors",
        };
        yield return new Setting("look.animations", "Hiệu ứng động", SettingKind.Toggle, SettingGroup.Look, "\uE768", value => WriteAnimations(value == Setting.On))
        {
            Value = SystemParameter.Read<int>(GetClientAreaAnimation) != 0 ? Setting.On : Setting.Off,
            Extra = true,
            Page = "ms-settings:easeofaccess-visualeffects",
        };
        yield return new Setting("taskbar.autohide", "Tự ẩn taskbar", SettingKind.Toggle, SettingGroup.Look, "\uE90E", value => WriteTaskbar(value == Setting.On))
        {
            Value = (ReadTaskbar() & AutoHide) != 0 ? Setting.On : Setting.Off,
            Page = "ms-settings:taskbar",
        };
    }

    // Windows coi như bật khi chưa có giá trị trong registry.
    static bool ReadPersonalize(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Personalize);
        return key?.GetValue(name) is not 0;
    }

    static void WritePersonalize(string name, int value)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(Personalize)) key.SetValue(name, value);
        Native.BroadcastSettingChange("ImmersiveColorSet");
    }

    const uint GetClientAreaAnimation = 0x1042, SetClientAreaAnimation = 0x1043, SetWindowAnimation = 0x49;

    static void WriteAnimations(bool on)
    {
        SystemParameter.WriteInline(SetClientAreaAnimation, on ? 1 : 0);
        // Hiệu ứng thu nhỏ và phóng to cửa sổ là một cài đặt riêng, nhưng trang Cài đặt của Windows đổi cả hai cùng lúc.
        var window = new AnimationInfo { Size = 8, MinimizeAnimation = on ? 1 : 0 };
        SystemParameter.Write(SetWindowAnimation, window.Size, window);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AnimationInfo { public uint Size; public int MinimizeAnimation; }

    const int AutoHide = 1, AlwaysOnTop = 2;

    static int ReadTaskbar()
    {
        const uint getState = 4;
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>() };
        return (int)SHAppBarMessage(getState, ref data);
    }

    static void WriteTaskbar(bool autoHide)
    {
        const uint setState = 0xA;
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = FindWindow("Shell_TrayWnd", null), Parameter = autoHide ? AutoHide : AlwaysOnTop };
        SHAppBarMessage(setState, ref data);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Message, Edge;
        public int Left, Top, Right, Bottom;
        public nint Parameter;
    }

    [DllImport("shell32.dll")]
    static extern nint SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindow(string windowClass, string? title);
}
