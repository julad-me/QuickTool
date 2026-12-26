using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuickTool;

/// <summary>Cửa sổ ẩn nhận tin nhắn từ Windows: bấm biểu tượng khay, phím tắt, và thông báo có cài đặt vừa đổi.</summary>
sealed class HostWindow : IDisposable
{
    const int HotkeyMessage = 0x0312, DisplayChange = 0x007E, SettingChange = 0x001A, DeviceChange = 0x0219;
    const int TrayMessage = 0x8001; // WM_APP + 1

    // Phải là cửa sổ thường, vì cửa sổ chỉ nhận tin nhắn (message-only) không nghe được các thông báo chung.
    readonly HwndSource _source = new(new HwndSourceParameters("QuickTool") { WindowStyle = unchecked((int)0x80000000), Width = 0, Height = 0 });
    readonly int _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    readonly Dictionary<int, string> _hotkeys = [];

    public nint Handle => _source.Handle;

    /// <summary>Bấm vào một biểu tượng khay: mã biểu tượng, và true nếu là chuột phải.</summary>
    public event Action<ushort, bool>? TrayClicked;

    /// <summary>Explorer vừa khởi động lại, mọi biểu tượng khay đã mất.</summary>
    public event Action? TaskbarRestarted;

    public event Action<string>? HotkeyPressed;

    /// <summary>Có cài đặt, màn hình hoặc thiết bị vừa thay đổi.</summary>
    public event Action? SystemChanged;

    public HostWindow() => _source.AddHook(OnMessage);

    nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int select = 0x400, keySelect = 0x401, contextMenu = 0x7B;
        switch (message)
        {
            case TrayMessage when (lParam & 0xFFFF) is select or keySelect or contextMenu:
                TrayClicked?.Invoke((ushort)(lParam >> 16), (lParam & 0xFFFF) == contextMenu);
                break;
            case HotkeyMessage when _hotkeys.TryGetValue((int)wParam, out var id):
                HotkeyPressed?.Invoke(id);
                break;
            case DisplayChange or SettingChange or DeviceChange:
                SystemChanged?.Invoke();
                break;
            case var _ when message == _taskbarCreated:
                TaskbarRestarted?.Invoke();
                break;
        }
        return 0;
    }

    /// <summary>Đăng ký lại toàn bộ phím tắt. Trả về mã của những mục có phím đang bị app khác chiếm.</summary>
    public List<string> SetHotkeys(IReadOnlyDictionary<string, string> hotkeys)
    {
        const uint noRepeat = 0x4000;
        foreach (var number in _hotkeys.Keys) UnregisterHotKey(Handle, number);
        _hotkeys.Clear();

        var taken = new List<string>();
        foreach (var (id, text) in hotkeys)
        {
            if (Hotkey.Parse(text) is not { } hotkey) continue;
            // Giá trị của ModifierKeys trùng với các cờ MOD_* của Windows.
            if (RegisterHotKey(Handle, _hotkeys.Count + 1, (uint)hotkey.Modifiers | noRepeat, hotkey.VirtualKey)) _hotkeys[_hotkeys.Count + 1] = id;
            else taken.Add(id);
        }
        return taken;
    }

    /// <summary>Thêm, cập nhật hoặc xóa một biểu tượng khay.</summary>
    public TrayIcon CreateIcon(ushort id) => new(Handle, id, TrayMessage);

    public void Dispose()
    {
        SetHotkeys(new Dictionary<string, string>());
        _source.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(nint window, int id);
}
