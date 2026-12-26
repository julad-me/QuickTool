using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace QuickTool;

/// <summary>Bảng nút mở từ biểu tượng khay. Tự ẩn khi bấm ra ngoài.</summary>
public partial class PanelWindow : Window
{
    readonly App _app;
    readonly Controller _controller;
    readonly ObservableCollection<Item> _tiles = [], _rows = [], _logics = [];

    // Bảng đang mở thì đọc lại đều đặn, để kịp thấy thiết bị vừa cắm hoặc cài đặt vừa đổi ở nơi khác.
    readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(1.5) };
    NativeWindow.Area _area;
    long _hiddenAt;

    public PanelWindow(App app)
    {
        InitializeComponent();
        (_app, _controller) = (app, app.Controller);
        (Tiles.ItemsSource, Rows.ItemsSource, Logics.ItemsSource) = (_tiles, _rows, _logics);
        _controller.Changed += Sync;
        _controller.SlideFailed += Report;
        _refresh.Tick += async (_, _) => await _controller.RefreshAsync();
        SizeChanged += (_, _) => { if (IsVisible) MoveToCorner(); };
        Deactivated += (_, _) => HideNow();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) HideNow(); };
        Sync();
    }

    public void Toggle()
    {
        // Bấm vào biểu tượng lúc bảng đang mở: bảng đã tự ẩn do mất tiêu điểm, nên không mở lại.
        if (IsVisible || Environment.TickCount64 - _hiddenAt < 300) HideNow();
        else ShowNow();
    }

    public void ShowNow()
    {
        if (IsVisible)
        {
            Activate();
            return;
        }
        _area = NativeWindow.WorkAreaAtCursor();
        ShowHint();
        var handle = new WindowInteropHelper(this).EnsureHandle();
        NativeWindow.UseAcrylic(this);
        // Giấu cho tới khi đặt xong vị trí, để bảng không loé lên ở chỗ cũ.
        NativeWindow.Cloak(handle, true);
        Show();
        MoveToCorner();
        Animate();
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () => NativeWindow.Cloak(handle, false));
        Activate();
        Scroller.ScrollToTop();
        Focus(); // Bấm Tab là vào nút đầu tiên, còn dùng chuột thì không thấy khung tiêu điểm.
        _refresh.Start();
        _ = _controller.RefreshAsync();
    }

    void HideNow()
    {
        if (!IsVisible) return;
        _refresh.Stop();
        _hiddenAt = Environment.TickCount64;
        Hide();
    }

    void Animate()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var time = TimeSpan.FromMilliseconds(180);
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(28, 0, time) { EasingFunction = ease });
        Body.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
    }

    /// <summary>Đưa trạng thái mới nhất lên các nút.</summary>
    void Sync()
    {
        var config = _controller.Config;
        var shown = _controller.Settings.Where(config.IsShown).ToList();
        var rows = shown
            .Where(s => s.Kind == SettingKind.Range || (s.Kind == SettingKind.Choice && s.Options.Count > 1))
            .OrderBy(s => s.Group).ThenBy(s => s.Kind == SettingKind.Range ? 0 : 1).ToList();

        SyncItems(_tiles, [.. shown.Where(s => s.Kind is SettingKind.Toggle or SettingKind.Action)]);
        SyncItems(_rows, rows);
        foreach (var row in _rows)
        {
            // Có hai màn hình trở lên thì phải ghi tên, nếu không sẽ có hai thanh độ sáng giống hệt nhau.
            var family = row.Id.Split(':')[0];
            row.ShowName = row.Kind != SettingKind.Range || row.Id.Contains(':') && rows.Count(r => r.Id.StartsWith(family + ":", StringComparison.Ordinal)) > 1;
            var switchId = rows.First(r => r.Id == row.Id).SwitchId;
            if (switchId is null || _controller.Find(switchId) is not { } toggle) { row.Switch = null; continue; }
            row.Switch ??= new Item(switchId);
            row.Switch.Update(toggle, _controller.IsBusy(switchId));
        }
        _logics.Sync(config.Logics, l => l.Id, i => i.Id, l => new Item(l.Id),
            (item, logic) => item.Update(logic, LogicEngine.Inspect(logic, _controller.Settings), _controller.IsBusy(logic.Id)));

        Welcome.Visibility = config.Welcomed ? Visibility.Collapsed : Visibility.Visible;
        WantHdr.Visibility = HdrIds.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        WantAudio.Visibility = _controller.Find(SettingIds.AudioOutput)?.Options.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    void SyncItems(ObservableCollection<Item> items, List<Setting> settings) => items.Sync(settings, s => s.Id, i => i.Id, s =>
    {
        var item = new Item(s.Id);
        item.Edited += (i, value) => _controller.Slide(i.Id, value);
        return item;
    }, (item, setting) => item.Update(setting, _controller.IsBusy(setting.Id)));

    List<string> HdrIds => [.. _controller.Settings.Where(s => s.Id.StartsWith(SettingIds.Hdr, StringComparison.Ordinal)).Select(s => s.Id)];

    static Item ItemOf(object sender) => (Item)((FrameworkElement)sender).DataContext;

    async void OnRun(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { IsBusy: false } item) Report(await _controller.RunAsync(item.Id));
    }

    async void OnOption(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is OptionItem { IsSelected: false, Owner.IsBusy: false } option)
            Report(await _controller.SetAsync(option.Owner.Id, option.Value));
    }

    /// <summary>Lăn chuột trên thanh kéo để tăng giảm, không cần bấm trúng nút kéo.</summary>
    void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (ItemOf(sender) is not { CanRun: true } item) return;
        item.Number += Math.Sign(e.Delta) * (item.Max - item.Min > 50 ? 2 : 1);
        e.Handled = true;
    }

    void OnItemMenu(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var menu = ItemMenu.ForPanel(_app, ItemOf(sender).Id);
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
    }

    void OnNewLogic(object sender, RoutedEventArgs e) => _app.EditLogic(null);

    void OnSettings(object sender, RoutedEventArgs e) => _app.ShowSettings();

    void OnWelcomeApply(object sender, RoutedEventArgs e)
    {
        var config = _controller.Config with { Welcomed = true };
        if (WantHdr.IsChecked == true) config = HdrIds.Aggregate(config, (c, id) => c.Pin(id, true));
        if (WantAudio is { IsChecked: true, Visibility: Visibility.Visible }) config = config.Pin(SettingIds.AudioOutput, true);
        _app.TrySave(config);
        if (WantVisible.IsChecked == true) _app.Tray.ShowMainIcon(true);
        if (WantAutostart.IsChecked == true) _app.TrySetAutostart(true);
    }

    void OnWelcomeSkip(object sender, RoutedEventArgs e) => _app.TrySave(_controller.Config with { Welcomed = true });

    /// <summary>Bảng đã tự hiện trạng thái mới, nên chỉ cần báo khi có lỗi.</summary>
    void Report(Outcome outcome)
    {
        if (!IsVisible)
        {
            if (outcome.Failed) _app.Report(outcome);
            return;
        }
        if (outcome.Failed)
        {
            Hint.Text = $"{outcome.Title}: {outcome.Text}";
            Hint.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        }
        else
        {
            ShowHint();
        }
    }

    void ShowHint()
    {
        var config = _controller.Config;
        Hint.Text = config.Pinned.Count + config.Hotkeys.Count == 0 && config.Welcomed ? "Chuột phải vào nút để đặt phím tắt hoặc đưa ra cạnh đồng hồ" : "";
        Hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
    }

    /// <summary>Đặt bảng vào góc dưới bên phải, theo pixel thật để đúng cả khi các màn hình có tỉ lệ khác nhau.</summary>
    void MoveToCorner()
    {
        const int gap = 12;
        var handle = new WindowInteropHelper(this).Handle;
        // Chuyển sang đúng màn hình trước, để WPF cập nhật tỉ lệ rồi mới tính kích thước.
        NativeWindow.Move(handle, _area.Left, _area.Top);
        var scale = VisualTreeHelper.GetDpi(this);
        MaxHeight = Math.Max(200, _area.Height / scale.DpiScaleY - 2 * gap);
        UpdateLayout();
        NativeWindow.Move(handle,
            _area.Right - (int)Math.Ceiling((ActualWidth + gap) * scale.DpiScaleX),
            _area.Bottom - (int)Math.Ceiling((ActualHeight + gap) * scale.DpiScaleY));
    }
}
