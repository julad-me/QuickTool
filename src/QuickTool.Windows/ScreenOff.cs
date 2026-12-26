using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Tắt màn hình ngay. Chạm chuột hoặc phím thì sáng lại.</summary>
static class ScreenOff
{
    public static IEnumerable<Setting> Read()
    {
        yield return new Setting("display.off", "Tắt màn hình", SettingKind.Action, SettingGroup.Display, "\uE7E8", _ => TurnOff());
    }

    static void TurnOff()
    {
        const nint everyone = 0xFFFF, monitorPower = 0xF170, off = 2;
        const uint systemCommand = 0x112;
        // Chờ người dùng buông chuột, nếu không màn hình sẽ sáng lại ngay.
        Thread.Sleep(1000);
        PostMessage(everyone, systemCommand, monitorPower, off);
    }

    [DllImport("user32.dll")]
    static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
