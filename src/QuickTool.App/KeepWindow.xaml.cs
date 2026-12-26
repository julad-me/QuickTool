using System.Windows;
using System.Windows.Threading;

namespace QuickTool;

/// <summary>Hỏi có giữ chế độ màn hình mới không. Không ai trả lời thì coi như không, phòng khi màn hình đã mất hình.</summary>
public partial class KeepWindow : Window
{
    readonly TaskCompletionSource<bool> _answer = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    int _seconds = 15;

    KeepWindow(string mode)
    {
        InitializeComponent();
        Question.Text = $"Giữ chế độ {mode}?";
        ShowSeconds();
        _timer.Tick += (_, _) =>
        {
            _seconds--;
            ShowSeconds();
            if (_seconds <= 0) Close();
        };
        Loaded += (_, _) =>
        {
            Activate();
            KeepButton.Focus();
            _timer.Start();
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _answer.TrySetResult(false);
        };
    }

    public static Task<bool> AskAsync(string mode)
    {
        var window = new KeepWindow(mode);
        window.Show();
        return window._answer.Task;
    }

    void ShowSeconds() => Countdown.Text = $"Tự trở lại như cũ sau {_seconds} giây. QuickTool chỉ hỏi một lần cho mỗi chế độ.";

    void OnKeep(object sender, RoutedEventArgs e)
    {
        _answer.TrySetResult(true);
        Close();
    }

    void OnBack(object sender, RoutedEventArgs e) => Close();
}
