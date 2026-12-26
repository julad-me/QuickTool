using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DTool;

/// <summary>Bảng nút mở từ khay. Tự ẩn khi bấm ra ngoài.</summary>
public partial class Flyout : Window
{
    public sealed record Tile(Logic Logic, LogicState State)
    {
        public bool CanRun => State.Problem is null;
        public string ToolTip => State.Problem ?? Logic.Description;
    }

    readonly Controller _controller;
    readonly Action _showSettings;
    // Bảng đang mở thì đọc lại đều đặn, để kịp thấy thiết bị vừa cắm hoặc rút.
    readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(1.5) };
    long _hiddenAt;
    bool _running;

    public Flyout(Controller controller, Action showSettings)
    {
        InitializeComponent();
        _controller = controller;
        _showSettings = showSettings;
        _controller.Changed += async () => { if (IsVisible) await RefreshAsync(); };
        _refresh.Tick += async (_, _) => { if (!_running) await RefreshAsync(); };
        SizeChanged += (_, _) => { if (IsVisible) MoveToCorner(); };
        Deactivated += (_, _) => HideNow();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) HideNow(); };
    }

    public async void Toggle()
    {
        // Bấm vào biểu tượng lúc bảng đang mở: bảng đã tự ẩn do mất tiêu điểm, nên không mở lại.
        if (IsVisible || Environment.TickCount64 - _hiddenAt < 300)
        {
            HideNow();
            return;
        }
        _corner = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        Message.Text = "";
        await RefreshAsync();
        Show();
        MoveToCorner();
        Activate();
        _refresh.Start();
    }

    System.Drawing.Rectangle _corner;

    void HideNow()
    {
        if (!IsVisible) return;
        _refresh.Stop();
        _hiddenAt = Environment.TickCount64;
        Hide();
    }

    async Task RefreshAsync()
    {
        try
        {
            var now = await _controller.ReadAsync();
            var tiles = _controller.Logics.Select(l => new Tile(l, LogicEngine.Inspect(l, now))).ToList();
            // Chỉ vẽ lại khi có thay đổi, để không mất tiêu điểm bàn phím.
            if (Tiles.ItemsSource is not List<Tile> old || !old.SequenceEqual(tiles)) Tiles.ItemsSource = tiles;
            Empty.Visibility = tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception e) { Message.Text = $"Không đọc được thiết bị: {e.Message}"; }
    }

    async void OnTile(object sender, RoutedEventArgs e)
    {
        if (_running || ((FrameworkElement)sender).DataContext is not Tile tile) return;
        _running = true;
        Message.Text = "";
        try
        {
            var result = await _controller.RunAsync(tile.Logic);
            if (!result.Ok) Message.Text = result.Error;
        }
        finally { _running = false; }
    }

    void OnSettings(object sender, RoutedEventArgs e)
    {
        HideNow();
        _showSettings();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const int cornerPreference = 33;
        var round = 2;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, cornerPreference, ref round, sizeof(int));
    }

    /// <summary>Đặt bảng vào góc dưới bên phải, theo pixel thật để đúng cả khi các màn hình có tỉ lệ khác nhau.</summary>
    void MoveToCorner()
    {
        const uint noSizeNoZOrderNoActivate = 0x1 | 0x4 | 0x10;
        const int gap = 12;
        var handle = new WindowInteropHelper(this).Handle;

        // Chuyển sang đúng màn hình trước, để WPF cập nhật tỉ lệ rồi mới tính kích thước.
        SetWindowPos(handle, 0, _corner.Left, _corner.Top, 0, 0, noSizeNoZOrderNoActivate);
        UpdateLayout();
        var scale = VisualTreeHelper.GetDpi(this);
        var x = _corner.Right - (int)Math.Ceiling((ActualWidth + gap) * scale.DpiScaleX);
        var y = _corner.Bottom - (int)Math.Ceiling((ActualHeight + gap) * scale.DpiScaleY);
        SetWindowPos(handle, 0, x, y, 0, 0, noSizeNoZOrderNoActivate);
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
