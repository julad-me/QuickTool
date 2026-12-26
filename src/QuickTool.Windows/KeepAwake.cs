using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Giữ máy và màn hình không tự tắt, cho tới khi tắt nút này hoặc thoát QuickTool.</summary>
static class KeepAwake
{
    const int DisplayRequired = 0, SystemRequired = 1;

    static readonly Lock Gate = new();
    static nint _request;
    static bool _on;

    public static IEnumerable<Setting> Read()
    {
        yield return new Setting("power.awake", "Giữ máy luôn thức", SettingKind.Toggle, SettingGroup.Power, "\uEC32", value => Write(value == Setting.On))
        {
            Value = _on ? Setting.On : Setting.Off,
            Page = "ms-settings:powersleep",
        };
    }

    static void Write(bool on)
    {
        lock (Gate)
        {
            if (_on == on) return;
            if (_request == 0) _request = Create();
            foreach (var type in (int[])[DisplayRequired, SystemRequired])
                Native.Check(on ? PowerSetRequest(_request, type) : PowerClearRequest(_request, type), on ? "giữ máy thức" : "cho máy ngủ lại");
            _on = on;
        }
    }

    static nint Create()
    {
        const uint simpleText = 1;
        // Lý do này hiện ra khi chạy "powercfg /requests".
        var reason = Marshal.StringToHGlobalUni("QuickTool: giữ máy luôn thức");
        try
        {
            var handle = PowerCreateRequest(new ReasonContext { Flags = simpleText, Text = reason });
            return handle is 0 or -1 ? throw new Win32Exception() : handle;
        }
        finally { Marshal.FreeHGlobal(reason); }
    }

    // Phần sau của cấu trúc chỉ dùng khi lý do nằm trong file tài nguyên.
    [StructLayout(LayoutKind.Sequential)]
    struct ReasonContext { public uint Version, Flags; public nint Text, Unused1, Unused2; }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern nint PowerCreateRequest(in ReasonContext context);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool PowerSetRequest(nint request, int type);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool PowerClearRequest(nint request, int type);
}
