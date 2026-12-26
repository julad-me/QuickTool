using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace QuickTool;

/// <summary>Những việc với cửa sổ mà WPF không có sẵn.</summary>
static class NativeWindow
{
    [StructLayout(LayoutKind.Sequential)]
    public record struct Area(int Left, int Top, int Right, int Bottom)
    {
        public readonly int Height => Bottom - Top;
    }

    /// <summary>Vùng không bị taskbar che, trên màn hình đang có con trỏ chuột.</summary>
    public static Area WorkAreaAtCursor()
    {
        const uint nearest = 2;
        GetCursorPos(out var cursor);
        var monitor = MonitorFromPoint(cursor, nearest);
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(monitor, ref info);
        // Khi taskbar tự ẩn, Windows tính cả chỗ của nó là vùng trống, nên phải tự chừa ra.
        if (info.Work == info.Bounds && GetWindowRect(FindWindow("Shell_TrayWnd", null), out var taskbar) && taskbar.Height < info.Bounds.Height / 2)
            info.Work.Bottom -= taskbar.Height;
        return info.Work;
    }

    /// <summary>Chuyển cửa sổ tới một điểm, giữ nguyên kích thước, thứ tự và tiêu điểm.</summary>
    public static void Move(nint window, int x, int y) => SetWindowPos(window, 0, x, y, 0, 0, 0x1 | 0x4 | 0x10);

    /// <summary>Giấu cửa sổ khỏi màn hình mà không ẩn nó, để vẽ và đặt vị trí xong rồi mới hiện ra.</summary>
    public static void Cloak(nint window, bool hidden) => SetAttribute(window, 13, hidden ? 1 : 0);

    /// <summary>Nền kính mờ và góc bo như các bảng nhỏ của Windows 11.</summary>
    public static void UseAcrylic(Window window)
    {
        const int cornerPreference = 33, round = 2, backdrop = 38, acrylic = 3;
        var handle = new WindowInteropHelper(window).Handle;
        SetAttribute(handle, cornerPreference, round);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) && !SystemParameters.HighContrast)
        {
            window.Background = Brushes.Transparent;
            // Theme Fluent của WPF đặt nền Mica mỗi khi đổi màu nền, nên phải đặt lại mỗi lần mở.
            SetAttribute(handle, backdrop, acrylic);
        }
        else
        {
            window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        }
    }

    /// <summary>Cho cửa sổ hiện mà không giành tiêu điểm, không nhận chuột và không có trong Alt+Tab.</summary>
    public static void MakePassive(nint window)
    {
        const int extendedStyle = -20;
        const nint transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
        SetWindowLongPtr(window, extendedStyle, GetWindowLongPtr(window, extendedStyle) | transparent | toolWindow | noActivate);
    }

    static void SetAttribute(nint window, int attribute, int value) => _ = DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));

    [StructLayout(LayoutKind.Sequential)]
    struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo { public uint Size; public Area Bounds, Work; public uint Flags; }

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindow(string windowClass, string? title);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint window, out Area area);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
