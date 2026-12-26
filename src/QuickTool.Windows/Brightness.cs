using System.Globalization;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>
/// Độ sáng của màn hình rời, qua DDC/CI. Chỉ có khi màn hình bật DDC/CI trong menu của nó.
/// Màn hình liền của laptop dùng API khác và đã có sẵn thanh kéo trong Windows, nên không làm ở đây.
/// </summary>
static class Brightness
{
    /// <summary>Mỗi lần hỏi màn hình mất tới vài trăm mili giây, nên nhớ lại câu trả lời.</summary>
    static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(1);

    static readonly Lock Gate = new();
    static readonly Dictionary<string, (int? Percent, DateTime Until)> Cache = [];

    public static IEnumerable<Setting> Read()
    {
        foreach (var display in Displays.List().DistinctBy(d => d.Source))
        {
            if (ReadPercent(display) is not { } percent) continue;
            yield return new Setting("brightness:" + display.Key, "Độ sáng" + display.Suffix, SettingKind.Range, SettingGroup.Display, "\uE706",
                value => Write(display, int.Parse(value, CultureInfo.InvariantCulture)))
            {
                Value = percent.ToString(CultureInfo.InvariantCulture),
                Unit = "%",
                ApplyOrder = 5, // Bật HDR làm nhiều màn hình đổi độ sáng, nên đặt độ sáng sau cùng.
                Page = "ms-settings:display",
            };
        }
    }

    static int? ReadPercent(Display display)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(display.Key, out var known) && known.Until > DateTime.UtcNow) return known.Percent;
            var percent = WithMonitor(display.Source, monitor => Query(monitor) is { } now ? (int?)ToPercent(now) : null);
            Cache[display.Key] = (percent, DateTime.UtcNow + (percent is null ? KeepFor * 5 : KeepFor));
            return percent;
        }
    }

    static void Write(Display display, int percent)
    {
        lock (Gate)
        {
            var ok = WithMonitor(display.Source, monitor =>
            {
                if (Query(monitor) is not { } now) return false;
                return Retry(() => SetMonitorBrightness(monitor, (uint)Math.Round(now.Min + (now.Max - now.Min) * percent / 100.0)));
            });
            if (!ok) throw new InvalidOperationException("Màn hình không trả lời. Hãy kiểm tra DDC/CI trong menu của màn hình");
            // Khi đang bật HDR, nhiều màn hình khóa độ sáng mà không báo lỗi. Hỏi lại sớm để hiện đúng số thật.
            Cache[display.Key] = (percent, DateTime.UtcNow.AddSeconds(2));
        }
    }

    static int ToPercent((uint Min, uint Current, uint Max) now) =>
        now.Max > now.Min ? (int)Math.Round(100.0 * (now.Current - now.Min) / (now.Max - now.Min)) : 0;

    static (uint Min, uint Current, uint Max)? Query(nint monitor)
    {
        uint min = 0, current = 0, max = 0;
        return Retry(() => GetMonitorBrightness(monitor, out min, out current, out max)) ? (min, current, max) : null;
    }

    /// <summary>Đường truyền DDC/CI hay rớt gói, nên thử lại vài lần.</summary>
    static bool Retry(Func<bool> action)
    {
        for (var i = 0; i < 3; i++)
        {
            if (action()) return true;
            Thread.Sleep(40);
        }
        return false;
    }

    /// <summary>Mở màn hình đang hiện vùng desktop <paramref name="source"/>. Trả về giá trị mặc định nếu không mở được.</summary>
    static T? WithMonitor<T>(string source, Func<nint, T> action)
    {
        nint found = 0;
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info) || info.Source != source) return true;
            found = monitor;
            return false;
        }, 0);
        if (found == 0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(found, out var count) || count == 0) return default;

        var physical = new PhysicalMonitor[count];
        if (!GetPhysicalMonitorsFromHMONITOR(found, count, physical)) return default;
        try { return action(physical[0].Handle); }
        finally { DestroyPhysicalMonitors(count, physical); }
    }

    delegate bool MonitorCallback(nint monitor, nint context, nint area, nint data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorInfo
    {
        public uint Size;
        public int Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Source;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
    struct PhysicalMonitor
    {
        public nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("user32.dll")]
    static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("dxva2.dll")]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);

    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll")]
    static extern bool GetMonitorBrightness(nint monitor, out uint min, out uint current, out uint max);

    [DllImport("dxva2.dll")]
    static extern bool SetMonitorBrightness(nint monitor, uint value);
}
