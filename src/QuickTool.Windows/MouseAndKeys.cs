using System.Globalization;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Gia tốc và tốc độ chuột, phím tắt Sticky Keys.</summary>
static class MouseAndKeys
{
    const uint GetMouse = 0x03, SetMouse = 0x04, GetMouseSpeed = 0x70, SetMouseSpeed = 0x71, GetStickyKeys = 0x3A, SetStickyKeys = 0x3B;
    const uint ShiftFiveTimes = 0x4;

    public static IEnumerable<Setting> Read()
    {
        yield return new Setting("mouse.acceleration", "Gia tốc chuột", SettingKind.Toggle, SettingGroup.Input, "\uE962",
            // Hai số đầu là ngưỡng mặc định của Windows khi bật "Enhance pointer precision".
            value => SystemParameter.Write(SetMouse, 0, value == Setting.On ? new Acceleration(6, 10, 1) : new Acceleration(0, 0, 0)))
        {
            Value = SystemParameter.Read<Acceleration>(GetMouse).Level != 0 ? Setting.On : Setting.Off,
            Page = "ms-settings:mousetouchpad",
        };
        yield return new Setting("mouse.speed", "Tốc độ chuột", SettingKind.Range, SettingGroup.Input, "\uE962",
            value => SystemParameter.WriteInline(SetMouseSpeed, int.Parse(value, CultureInfo.InvariantCulture)))
        {
            Value = SystemParameter.Read<int>(GetMouseSpeed).ToString(CultureInfo.InvariantCulture),
            Min = 1,
            Max = 20,
            Extra = true,
            Page = "ms-settings:mousetouchpad",
        };
        yield return new Setting("keys.sticky", "Bấm Shift 5 lần để bật Sticky Keys", SettingKind.Toggle, SettingGroup.Input, "\uE765", value =>
        {
            var keys = ReadStickyKeys();
            keys.Flags = value == Setting.On ? keys.Flags | ShiftFiveTimes : keys.Flags & ~ShiftFiveTimes;
            SystemParameter.Write(SetStickyKeys, keys.Size, keys);
        })
        {
            Value = (ReadStickyKeys().Flags & ShiftFiveTimes) != 0 ? Setting.On : Setting.Off,
            Extra = true,
            Page = "ms-settings:easeofaccess-keyboard",
        };
    }

    static StickyKeys ReadStickyKeys() => SystemParameter.Read(GetStickyKeys, 8, new StickyKeys { Size = 8 });

    [StructLayout(LayoutKind.Sequential)]
    record struct Acceleration(int Threshold1, int Threshold2, int Level);

    [StructLayout(LayoutKind.Sequential)]
    struct StickyKeys { public uint Size, Flags; }
}
