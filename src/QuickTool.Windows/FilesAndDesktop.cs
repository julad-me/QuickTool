using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>File ẩn, đuôi file và biểu tượng trên desktop.</summary>
static class FilesAndDesktop
{
    const uint ShowHiddenFiles = 0x1, ShowExtensions = 0x2;

    public static IEnumerable<Setting> Read()
    {
        yield return Explorer("files.hidden", "Hiện file ẩn", "\uE890", ShowHiddenFiles);
        yield return Explorer("files.extensions", "Hiện đuôi file", "\uE8A5", ShowExtensions);
        yield return new Setting("desktop.icons", "Biểu tượng desktop", SettingKind.Toggle, SettingGroup.Files, "\uE7F4",
            value => Native.Check(Desktop().SetCurrentFolderFlags(NoIcons, value == Setting.On ? 0 : NoIcons)))
        {
            Value = (DesktopFlags() & NoIcons) == 0 ? Setting.On : Setting.Off,
        };
    }

    // Hai cờ này nằm ở hai bit đầu của cấu trúc SHELLSTATE, đúng bằng số của mặt nạ.
    static Setting Explorer(string id, string name, string glyph, uint mask) =>
        new(id, name, SettingKind.Toggle, SettingGroup.Files, glyph, value =>
        {
            var state = new ShellState { Flags = value == Setting.On ? mask : 0 };
            SHGetSetSettings(ref state, mask, true);
        })
        {
            Value = (ReadExplorer(mask) & mask) != 0 ? Setting.On : Setting.Off,
            Page = "ms-settings:developers",
        };

    static uint ReadExplorer(uint mask)
    {
        var state = new ShellState();
        SHGetSetSettings(ref state, mask, false);
        return state.Flags;
    }

    [StructLayout(LayoutKind.Sequential, Size = 32)]
    struct ShellState { public uint Flags; }

    [DllImport("shell32.dll")]
    static extern void SHGetSetSettings(ref ShellState state, uint mask, bool set);

    const uint NoIcons = 0x1000; // FWF_NOICONS

    static uint DesktopFlags()
    {
        Native.Check(Desktop().GetCurrentFolderFlags(out var flags));
        return flags;
    }

    /// <summary>Tìm khung hiển thị của desktop trong explorer.exe.</summary>
    static IFolderView2 Desktop()
    {
        const int desktopWindow = 8, needObject = 1;
        object location = 0, root = null!; // CSIDL_DESKTOP
        var windows = (IShellWindows)new ShellWindows();
        var services = (IServiceProvider)windows.FindWindowSW(ref location, ref root, desktopWindow, out _, needObject);
        var topLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        Native.Check(services.QueryService(topLevelBrowser, typeof(IShellBrowser).GUID, out var browser));
        Native.Check(((IShellBrowser)browser).QueryActiveShellView(out var view));
        return (IFolderView2)view;
    }

    [ComImport, Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")]
    class ShellWindows;

    // Những hàm không dùng vẫn được khai báo để giữ đúng vị trí trong bảng hàm.
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows
    {
        void GetCount();
        void Item();
        void NewEnum();
        void Register();
        void RegisterPending();
        void Revoke();
        void OnNavigate();
        void OnActivated();
        [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW(ref object location, ref object root, int windowClass, out int window, int options);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider
    {
        [PreserveSig] HResult QueryService(in Guid service, in Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        void GetWindow();
        void ContextSensitiveHelp();
        void InsertMenus();
        void SetMenu();
        void RemoveMenus();
        void SetStatusText();
        void EnableModeless();
        void TranslateAccelerator();
        void BrowseObject();
        void GetViewStateStream();
        void GetControlWindow();
        void SendControlMsg();
        [PreserveSig] HResult QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView2
    {
        void GetCurrentViewMode();
        void SetCurrentViewMode();
        void GetFolder();
        void Item();
        void ItemCount();
        void Items();
        void GetSelectionMarkedItem();
        void GetFocusedItem();
        void GetItemPosition();
        void GetSpacing();
        void GetDefaultSpacing();
        void GetAutoArrange();
        void SelectItem();
        void SelectAndPositionItems();
        void SetGroupBy();
        void GetGroupBy();
        void SetViewProperty();
        void GetViewProperty();
        void SetTileViewProperties();
        void SetExtendedTileViewProperties();
        void SetText();
        [PreserveSig] HResult SetCurrentFolderFlags(uint mask, uint flags);
        [PreserveSig] HResult GetCurrentFolderFlags(out uint flags);
    }
}
