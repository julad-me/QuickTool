using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>HDR của từng màn hình, qua API DisplayConfig.</summary>
static class Hdr
{
    // Từ 24H2, Windows tách HDR khỏi "advanced color", nên cần cặp lệnh mới.
    static readonly bool HasHdrStateApi = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 26100);

    public static IEnumerable<Setting> Read()
    {
        foreach (var display in Displays.List())
        {
            bool supported, on;
            try { (supported, on) = ReadState(display); }
            catch (Win32Exception) { continue; } // Màn hình ảo thường không cho đọc.
            if (!supported) continue;

            yield return new Setting(SettingIds.Hdr + display.Key, "HDR" + display.Suffix, SettingKind.Toggle, SettingGroup.Display, "HDR",
                value => Write(display, value == Setting.On))
            {
                Value = on ? Setting.On : Setting.Off,
                InMenu = true,
                ApplyOrder = 4,
                Timeout = TimeSpan.FromSeconds(10),
                Page = "ms-settings:display-hdr",
            };
        }
    }

    static void Write(Display display, bool on)
    {
        const int setAdvancedColorState = 10, setHdrState = 16;
        var request = new SetState
        {
            Header = Displays.Header<SetState>(HasHdrStateApi ? setHdrState : setAdvancedColorState, display.Adapter, display.TargetId),
            Value = on ? 1u : 0u,
        };
        Native.Check(DisplayConfigSetDeviceInfo(ref request), "đổi HDR");
    }

    static (bool Supported, bool On) ReadState(Display display)
    {
        const int getAdvancedColorInfo = 9, getAdvancedColorInfo2 = 15, hdrColorMode = 2;
        if (HasHdrStateApi)
        {
            var info = new AdvancedColorInfo2 { Header = Displays.Header<AdvancedColorInfo2>(getAdvancedColorInfo2, display.Adapter, display.TargetId) };
            Native.Check(DisplayConfigGetDeviceInfo(ref info), "đọc trạng thái HDR");
            return ((info.Value & 0x10) != 0, info.ActiveColorMode == hdrColorMode);
        }

        var old = new AdvancedColorInfo { Header = Displays.Header<AdvancedColorInfo>(getAdvancedColorInfo, display.Adapter, display.TargetId) };
        Native.Check(DisplayConfigGetDeviceInfo(ref old), "đọc trạng thái HDR");
        bool supported = (old.Value & 0x1) != 0, enabled = (old.Value & 0x2) != 0, wideColorOnly = (old.Value & 0x4) != 0;
        return (supported && !wideColorOnly, enabled && !wideColorOnly);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AdvancedColorInfo { public Displays.InfoHeader Header; public uint Value, ColorEncoding, BitsPerColorChannel; }

    [StructLayout(LayoutKind.Sequential)]
    struct AdvancedColorInfo2 { public Displays.InfoHeader Header; public uint Value, ColorEncoding, BitsPerColorChannel, ActiveColorMode; }

    [StructLayout(LayoutKind.Sequential)]
    struct SetState { public Displays.InfoHeader Header; public uint Value; }

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo2 packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigSetDeviceInfo(ref SetState packet);
}
