using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows;

namespace QuickTool;

/// <summary>Một hàng trong cửa sổ Cài đặt.</summary>
public sealed class ManageRow(string id) : Observable
{
    public string Id { get; } = id;
    public bool IsLogic { get; } = id.StartsWith(Logic.IdPrefix, StringComparison.Ordinal);
    public string Name { get; set => Set(ref field, value); } = "";
    public string Glyph { get; set => Set(ref field, value); } = "";
    public string Detail { get; set => Set(ref field, value); } = "";
    public string? Hotkey { get; set => Set(ref field, value); }
    public bool IsPinned { get; set => Set(ref field, value); }
    public bool IsShown { get; set => Set(ref field, value); }

    /// <summary>Bấm một lần là xong việc, nên đặt được phím tắt và ghim được cạnh đồng hồ. Thanh kéo thì không.</summary>
    public bool CanRunInOneClick { get; set => Set(ref field, value); } = true;
}

/// <summary>Cài đặt của chính QuickTool: khởi động, logic, phím tắt và những gì hiện ở đâu.</summary>
public partial class SettingsWindow : Window
{
    readonly App _app;
    readonly Controller _controller;
    readonly ObservableCollection<ManageRow> _logics = [], _settings = [];

    public SettingsWindow(App app)
    {
        InitializeComponent();
        (_app, _controller) = (app, app.Controller);
        (Logics.ItemsSource, Settings.ItemsSource) = (_logics, _settings);
        Version.Text = "QuickTool " + Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        _controller.Changed += Sync;
        Activated += (_, _) => Sync(); // Người dùng có thể vừa kéo biểu tượng bằng tay.
        Closed += (_, _) => _controller.Changed -= Sync;
        Sync();
        _ = _controller.RefreshAsync();
    }

    void Sync()
    {
        var config = _controller.Config;
        StartWithWindows.IsChecked = Autostart.Enabled;
        AlwaysVisible.IsChecked = _app.Tray.IsMainIconVisible;
        PanelKey.Content = config.Hotkeys.GetValueOrDefault(Config.PanelId) ?? "Đặt phím";
        NoLogic.Visibility = config.Logics.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LogicKeyTitle.Visibility = LogicPinTitle.Visibility = config.Logics.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _logics.Sync(config.Logics, l => l.Id, r => r.Id, l => new ManageRow(l.Id), (row, logic) =>
        {
            (row.Name, row.Glyph, row.Detail) = (logic.Name, logic.Glyph, logic.Description);
            SyncChoices(row, config);
        });
        // Cài đặt chỉ có một lựa chọn thì không có gì để đổi.
        var settings = _controller.Settings.Where(s => s.Kind != SettingKind.Choice || s.Options.Count > 1).OrderBy(s => s.Group).ToList();
        _settings.Sync(settings, s => s.Id, r => r.Id, s => new ManageRow(s.Id), (row, setting) =>
        {
            (row.Name, row.Glyph, row.Detail) = (setting.Name, setting.Glyph, setting.Problem ?? setting.Text);
            row.IsShown = config.IsShown(setting);
            row.CanRunInOneClick = setting.Kind != SettingKind.Range;
            SyncChoices(row, config);
        });
    }

    static void SyncChoices(ManageRow row, Config config)
    {
        row.Hotkey = config.Hotkeys.GetValueOrDefault(row.Id);
        row.IsPinned = config.Pinned.Contains(row.Id);
    }

    static ManageRow RowOf(object sender) => (ManageRow)((FrameworkElement)sender).DataContext;

    /// <summary>Lưu lựa chọn mới rồi vẽ lại, để công tắc quay về đúng chỗ nếu không lưu được.</summary>
    void Save(Config config)
    {
        _app.TrySave(config);
        Sync();
    }

    void OnHotkey(object sender, RoutedEventArgs e) => _app.AskHotkey(RowOf(sender).Id);

    void OnPanelHotkey(object sender, RoutedEventArgs e) => _app.AskHotkey(Config.PanelId);

    void OnPin(object sender, RoutedEventArgs e) => Save(_controller.Config.Pin(RowOf(sender).Id, !RowOf(sender).IsPinned));

    void OnShow(object sender, RoutedEventArgs e) => Save(_controller.Config.Show(RowOf(sender).Id, !RowOf(sender).IsShown));

    void OnUp(object sender, RoutedEventArgs e) => Save(_controller.Config.Move(RowOf(sender).Id, -1));

    void OnDown(object sender, RoutedEventArgs e) => Save(_controller.Config.Move(RowOf(sender).Id, 1));

    void OnAdd(object sender, RoutedEventArgs e) => _app.EditLogic(null);

    void OnEdit(object sender, RoutedEventArgs e) => _app.EditLogic(_controller.FindLogic(RowOf(sender).Id));

    void OnDelete(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (MessageBox.Show(this, $"Xóa logic \"{row.Name}\"?", "QuickTool", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
            Save(_controller.Config.Remove(row.Id));
    }

    void OnAutostart(object sender, RoutedEventArgs e)
    {
        _app.TrySetAutostart(!Autostart.Enabled);
        Sync();
    }

    void OnAlwaysVisible(object sender, RoutedEventArgs e)
    {
        _app.Tray.ShowMainIcon(!_app.Tray.IsMainIconVisible);
        Sync();
    }
}
