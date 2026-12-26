using System.Globalization;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Tần số quét và độ phân giải của từng màn hình.</summary>
static class ScreenMode
{
    public static IEnumerable<Setting> Read()
    {
        // Hai màn hình nhân đôi dùng chung một chế độ.
        foreach (var display in Displays.List().DistinctBy(d => d.Source))
        {
            var modes = List(display.Source);
            var current = Current(display.Source).Mode;
            var resolutionId = "resolution:" + display.Key;
            var common = new Setting("", "", SettingKind.Choice, SettingGroup.Display, "", _ => { })
            {
                NeedsConfirm = true,
                Timeout = TimeSpan.FromSeconds(10),
                Page = "ms-settings:display-advanced",
            };

            yield return common with
            {
                Id = "rate:" + display.Key,
                Name = "Tần số quét" + display.Suffix,
                Glyph = "\uE916",
                Value = Text(current.Hertz),
                Options = [.. DisplayModes.Rates(modes, current).Select(hz => new Option(Text(hz), hz + " Hz"))],
                Apply = value => Write(display.Source, Current(display.Source).Mode with { Hertz = int.Parse(value, CultureInfo.InvariantCulture) }),
                DependsOn = resolutionId,
                ApplyOrder = 3,
            };
            yield return common with
            {
                Id = resolutionId,
                Name = "Độ phân giải" + display.Suffix,
                Glyph = "\uE799",
                Value = current.Resolution,
                Options = [.. DisplayModes.Resolutions(modes, current).Select(m => new Option(m.Resolution, $"{m.Width} × {m.Height}"))],
                Apply = value =>
                {
                    var now = Current(display.Source).Mode;
                    var target = List(display.Source).First(m => m.Resolution == value);
                    Write(display.Source, target with { Hertz = DisplayModes.RateFor(List(display.Source), value, now.Hertz) });
                },
                ApplyOrder = 2,
                Extra = true,
            };
        }
    }

    static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    static List<DisplayMode> List(string source)
    {
        const uint interlaced = 2;
        var modes = new HashSet<DisplayMode>();
        var raw = NewDevMode();
        for (var i = 0; EnumDisplaySettingsEx(source, i, ref raw, 0); i++)
        {
            if (raw.BitsPerPixel == 32 && (raw.DisplayFlags & interlaced) == 0) modes.Add(raw.Mode);
        }
        return [.. modes];
    }

    static DevMode Current(string source)
    {
        const int currentSettings = -1;
        var mode = NewDevMode();
        Native.Check(EnumDisplaySettingsEx(source, currentSettings, ref mode, 0), "đọc chế độ màn hình");
        return mode;
    }

    static void Write(string source, DisplayMode mode)
    {
        const uint test = 2, saveForThisUser = 1;
        const uint widthHeightAndFrequency = 0x80000 | 0x100000 | 0x400000;
        var raw = Current(source);
        raw.Width = (uint)mode.Width;
        raw.Height = (uint)mode.Height;
        raw.Frequency = (uint)mode.Hertz;
        raw.Fields = widthHeightAndFrequency;

        // Hỏi trước để không gửi cho màn hình một chế độ nó không nhận.
        var result = ChangeDisplaySettingsEx(source, ref raw, 0, test, 0);
        if (result == 0) result = ChangeDisplaySettingsEx(source, ref raw, 0, saveForThisUser, 0);
        if (result != 0) throw new InvalidOperationException($"Màn hình không nhận chế độ {mode.Width} × {mode.Height}, {mode.Hertz} Hz (mã {result})");
    }

    static DevMode NewDevMode() => new() { Size = (ushort)Marshal.SizeOf<DevMode>() };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public ushort SpecVersion, DriverVersion, Size, DriverExtra;
        public uint Fields;
        public int X, Y;
        public uint Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TrueType, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public ushort LogPixels;
        public uint BitsPerPixel, Width, Height, DisplayFlags, Frequency;
        public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;

        public readonly DisplayMode Mode => new((int)Width, (int)Height, (int)Frequency);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumDisplaySettingsEx(string device, int index, ref DevMode mode, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, nint window, uint flags, nint parameter);
}
