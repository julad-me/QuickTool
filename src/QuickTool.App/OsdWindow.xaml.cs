using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace QuickTool;

/// <summary>Dòng báo nhỏ hiện một lát ở giữa cạnh dưới màn hình, khi đổi cài đặt mà không mở bảng nút.</summary>
public partial class OsdWindow : Window
{
    readonly DispatcherTimer _hide = new();

    public OsdWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeWindow.MakePassive(new WindowInteropHelper(this).Handle);
        _hide.Tick += (_, _) => Fade(0);
    }

    public void Show(Outcome outcome)
    {
        Symbol.Glyph = outcome.Glyph;
        Symbol.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty,
            outcome.Failed ? "SystemFillColorCriticalBrush" : "AccentTextFillColorPrimaryBrush");
        (Heading.Text, Message.Text) = (outcome.Title, outcome.Text);

        Show();
        UpdateLayout();
        const int gap = 24;
        var area = NativeWindow.WorkAreaAtCursor();
        var handle = new WindowInteropHelper(this).Handle;
        NativeWindow.Move(handle, area.Left, area.Top);
        var scale = VisualTreeHelper.GetDpi(this);
        NativeWindow.Move(handle,
            (area.Left + area.Right - (int)(ActualWidth * scale.DpiScaleX)) / 2,
            area.Bottom - (int)((ActualHeight + gap) * scale.DpiScaleY));

        Fade(1);
        _hide.Stop();
        // Lỗi cần nhiều thời gian đọc hơn.
        _hide.Interval = TimeSpan.FromSeconds(outcome.Failed ? 6 : 1.6);
        _hide.Start();
    }

    void Fade(double opacity)
    {
        _hide.Stop();
        var animation = new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 150 : 0));
        if (opacity == 0) animation.Completed += (_, _) => { if (Body.Opacity == 0) Hide(); };
        Body.BeginAnimation(OpacityProperty, animation);
    }
}
