using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuickTool;

/// <summary>Các biểu tượng cạnh đồng hồ: một cái chính để mở bảng nút, và một cái cho mỗi mục người dùng đã ghim.</summary>
public sealed class Tray : IDisposable
{
    const ushort MainId = 1;

    readonly App _app;
    readonly HostWindow _host;
    readonly TrayIcon _main;
    readonly Dictionary<string, (TrayIcon Icon, string Look)> _pinned = [];

    internal Tray(App app, HostWindow host)
    {
        (_app, _host) = (app, host);
        _main = host.CreateIcon(MainId);
        host.TrayClicked += OnClick;
        host.TaskbarRestarted += () =>
        {
            _main.AddAgain();
            foreach (var (icon, _) in _pinned.Values) icon.AddAgain();
        };
        app.Controller.Changed += Update;
        // Windows nhớ biểu tượng theo đường dẫn của file, nên khi app đổi tên thì phải đưa ra taskbar lại.
        var bringBack = TaskbarCorner.IsVisible(MainId) is null && OldName.IconWasVisible(MainId);
        ShowMain();
        if (bringBack) PutOnTaskbar(MainId);
        Update();
    }

    static bool TaskbarIsLight
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is 1;
        }
    }

    static int IconSize => Math.Max(16, GetSystemMetricsForDpi(49, GetDpiForSystem())); // SM_CXSMICON

    public bool IsMainIconVisible => TaskbarCorner.IsVisible(MainId) == true;

    /// <summary>Đưa biểu tượng chính ra hẳn taskbar, hoặc cất lại vào mũi tên ^.</summary>
    public void ShowMainIcon(bool visible) => TaskbarCorner.SetVisible(MainId, visible);

    void ShowMain()
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
        using (stream)
        {
            var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, default, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var size = IconSize;
            var frame = decoder.Frames.OrderBy(f => f.PixelWidth).FirstOrDefault(f => f.PixelWidth >= size) ?? decoder.Frames.MaxBy(f => f.PixelWidth)!;
            _main.Show(Icon.ToHandle(frame), "QuickTool");
        }
    }

    /// <summary>Thêm, bớt và vẽ lại biểu tượng của các mục đã ghim.</summary>
    void Update()
    {
        var pinned = _app.Controller.Config.Pinned;
        foreach (var id in _pinned.Keys.Except(pinned).ToList())
        {
            _pinned[id].Icon.Dispose();
            _pinned.Remove(id);
        }
        foreach (var id in pinned)
        {
            if (Describe(id) is not var (glyph, tip, isOn)) continue;
            var light = TaskbarIsLight;
            var look = $"{glyph}|{tip}|{isOn}|{light}|{IconSize}";
            var isNew = !_pinned.TryGetValue(id, out var current);
            if (!isNew && current.Look == look) continue;

            var icon = isNew ? _host.CreateIcon(NewNumber(id)) : current.Icon;
            var color = light ? Colors.Black : Colors.White;
            if (!isOn) color.A = 0x80;
            icon.Show(Icon.ToHandle(Icon.Draw(glyph, IconSize, color)), tip);
            _pinned[id] = (icon, look);
            if (isNew) PutOnTaskbar(icon.Id); // Ghim là để thấy ngay.
        }
    }

    /// <summary>Đưa biểu tượng vừa tạo ra hẳn taskbar. Windows cần một lúc để ghi nhận biểu tượng mới.</summary>
    static async void PutOnTaskbar(ushort number)
    {
        for (var i = 0; i < 10; i++)
        {
            await Task.Delay(300);
            if (TaskbarCorner.IsVisible(number) is not { } visible) continue;
            if (!visible) TaskbarCorner.SetVisible(number, true);
            return;
        }
    }

    (string Glyph, string Tip, bool IsOn)? Describe(string id)
    {
        if (_app.Controller.FindLogic(id) is { } logic)
        {
            var state = LogicEngine.Inspect(logic, _app.Controller.Settings);
            return (logic.Glyph, $"{logic.Name}: {state.Problem ?? (state.Active ? "đang dùng" : "bấm để áp dụng")}", state.Active);
        }
        // Thiết bị đang rút thì giữ nguyên biểu tượng cũ, mờ đi.
        return _app.Controller.Find(id) is { } setting
            ? (setting.CurrentGlyph, setting.Kind == SettingKind.Action ? setting.Name : $"{setting.Name}: {setting.Text}", setting.Kind != SettingKind.Toggle || setting.IsOn)
            : null;
    }

    /// <summary>Số cố định theo mã của mục, để Windows nhớ đúng vị trí từng biểu tượng sau khi mở lại máy.</summary>
    ushort NewNumber(string id)
    {
        var hash = 2166136261u; // FNV-1a
        foreach (var c in id) hash = (hash ^ c) * 16777619;
        var number = (ushort)(100 + hash % 60000);
        while (_pinned.Values.Any(p => p.Icon.Id == number)) number++;
        return number;
    }

    void OnClick(ushort number, bool right)
    {
        if (number == MainId)
        {
            if (right) Open(MainMenu());
            else _app.Panel.Toggle();
            return;
        }
        var id = _pinned.FirstOrDefault(p => p.Value.Icon.Id == number).Key;
        if (id is null) return;
        if (right) Open(ItemMenu.ForPinned(_app, id));
        else _app.RunAndReport(id);
    }

    ContextMenu MainMenu()
    {
        var menu = new ContextMenu();
        var controller = _app.Controller;
        foreach (var logic in controller.Config.Logics)
        {
            var state = LogicEngine.Inspect(logic, controller.Settings);
            var item = ItemMenu.Add(menu, logic.Glyph, logic.Name, () => _app.RunAndReport(logic.Id), state.Active);
            item.IsEnabled = state.Problem is null;
            item.ToolTip = state.Problem ?? logic.Description;
            ToolTipService.SetShowOnDisabled(item, true);
        }
        foreach (var setting in controller.Settings.Where(s => s.InMenu))
        {
            if (menu.Items.Count > 0 && (setting.Kind == SettingKind.Choice || menu.Items.Count == controller.Config.Logics.Count)) menu.Items.Add(new Separator());
            if (setting.Kind == SettingKind.Choice) ItemMenu.AddOptions(menu, _app, setting);
            else ItemMenu.Add(menu, setting.CurrentGlyph, setting.Name, () => _app.RunAndReport(setting.Id), setting.IsOn);
        }
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        ItemMenu.Add(menu, "\uE710", "Tạo logic...", () => _app.EditLogic(null));
        ItemMenu.Add(menu, "\uE713", "Cài đặt QuickTool...", _app.ShowSettings);
        ItemMenu.Add(menu, "\uE711", "Thoát QuickTool", _app.Shutdown);
        return menu;
    }

    static void Open(ContextMenu menu)
    {
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        // Không đưa menu lên trước thì nó không tự đóng khi bấm ra ngoài.
        if (PresentationSource.FromVisual(menu) is HwndSource source) SetForegroundWindow(source.Handle);
    }

    public void Dispose()
    {
        _app.Controller.Changed -= Update;
        _main.Dispose(); // Không xóa thì biểu tượng còn sót lại trên taskbar.
        foreach (var (icon, _) in _pinned.Values) icon.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
