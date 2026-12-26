using System.Windows;
using System.Windows.Input;

namespace QuickTool;

/// <summary>Chờ người dùng nhấn một tổ hợp phím rồi lưu luôn.</summary>
public partial class HotkeyWindow : Window
{
    readonly Func<string?, bool> _save;

    /// <param name="save">Lưu phím mới, hoặc null để bỏ phím. Trả về false nếu Windows không cho dùng phím đó.</param>
    public HotkeyWindow(string name, string? current, Func<string?, bool> save)
    {
        InitializeComponent();
        _save = save;
        Heading.Text = $"Phím tắt cho \"{name}\"";
        Keys.Text = current ?? "Đang chờ bạn nhấn phím";
        if (current is null) Keys.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
        ClearButton.IsEnabled = current is not null;
        Loaded += (_, _) => Activate();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        // Giữ Alt thì WPF báo phím thật ở SystemKey.
        var hotkey = new Hotkey(Keyboard.Modifiers | (IsWinDown ? ModifierKeys.Windows : 0), e.Key == Key.System ? e.SystemKey : e.Key);
        if (hotkey is { Key: Key.Escape, Modifiers: ModifierKeys.None }) Close();
        else if (Hotkey.IsModifier(hotkey.Key)) return;
        else if (!hotkey.IsUsable) ShowProblem("Cần có Ctrl, Alt hoặc Win, để không chiếm mất phím gõ chữ.");
        else if (_save(hotkey.ToString())) Close();
        else ShowProblem($"{hotkey} đang được Windows hoặc app khác dùng. Hãy chọn tổ hợp khác.");
    }

    static bool IsWinDown => Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin);

    void ShowProblem(string text)
    {
        Problem.Text = text;
        Problem.Visibility = Visibility.Visible;
    }

    void OnClear(object sender, RoutedEventArgs e)
    {
        _save(null);
        Close();
    }

    void OnClose(object sender, RoutedEventArgs e) => Close();
}
