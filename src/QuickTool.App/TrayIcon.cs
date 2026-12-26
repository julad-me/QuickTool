using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Một biểu tượng cạnh đồng hồ. Mã số cố định để Windows nhớ được vị trí của nó.</summary>
sealed class TrayIcon(nint window, ushort id, int message) : IDisposable
{
    const uint Add = 0, Modify = 1, Delete = 2, SetVersion = 4;

    nint _icon;
    string _tip = "";
    bool _added;

    public ushort Id => id;

    /// <param name="icon">Biểu tượng HICON. Lớp này giữ và tự hủy nó khi có biểu tượng mới.</param>
    public void Show(nint icon, string tip)
    {
        var old = _icon;
        (_icon, _tip) = (icon, tip);
        Update();
        if (old != 0) DestroyIcon(old);
    }

    /// <summary>Thêm lại sau khi explorer.exe khởi động lại.</summary>
    public void AddAgain()
    {
        _added = false;
        Update();
    }

    void Update()
    {
        const uint hasMessage = 1, hasIcon = 2, hasTip = 4, showStandardTip = 0x80, newestVersion = 4;
        var data = NewData();
        data.Flags = hasMessage | hasIcon | hasTip | showStandardTip;
        data.CallbackMessage = message;
        data.Icon = _icon;
        data.Tip = _tip.Length < 128 ? _tip : _tip[..127];
        if (_added && Shell_NotifyIcon(Modify, ref data)) return;

        _added = Shell_NotifyIcon(Add, ref data);
        if (!_added) return; // Taskbar chưa sẵn sàng. Khi có, nó gửi tin TaskbarCreated.
        data.Version = newestVersion;
        Shell_NotifyIcon(SetVersion, ref data);
    }

    public void Dispose()
    {
        var data = NewData();
        if (_added) Shell_NotifyIcon(Delete, ref data);
        if (_icon != 0) DestroyIcon(_icon);
        (_icon, _added) = (0, false);
    }

    NotifyIconData NewData() => new() { Size = (uint)Marshal.SizeOf<NotifyIconData>(), Window = window, Id = id, Tip = "", Info = "", InfoTitle = "" };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags;
        public int CallbackMessage;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIcon(uint action, ref NotifyIconData data);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint icon);
}
