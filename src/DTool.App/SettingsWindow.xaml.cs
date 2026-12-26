using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DTool;

/// <summary>Danh sách logic: thêm, sửa, xóa, sắp thứ tự.</summary>
public partial class SettingsWindow : Window
{
    readonly Controller _controller;

    public SettingsWindow(Controller controller)
    {
        InitializeComponent();
        _controller = controller;
        StartWithWindows.IsChecked = Autostart.Enabled;
        _controller.Changed += Reload;
        Closed += (_, _) => _controller.Changed -= Reload;
        Reload();
    }

    Logic? Selected => List.SelectedItem as Logic;

    void Reload()
    {
        var id = Selected?.Id;
        List.ItemsSource = _controller.Logics;
        List.SelectedItem = _controller.Logics.FirstOrDefault(l => l.Id == id);
        UpdateButtons();
    }

    void UpdateButtons()
    {
        EditButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;
        UpButton.IsEnabled = List.SelectedIndex > 0;
        DownButton.IsEnabled = Selected is not null && List.SelectedIndex < List.Items.Count - 1;
    }

    void Save(List<Logic> logics)
    {
        try { _controller.Save(logics); }
        catch (Exception e)
        {
            MessageBox.Show(this, $"Không lưu được: {e.Message}", "DTool", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    async Task EditAsync(Logic? existing)
    {
        SystemSnapshot now;
        try { now = await _controller.ReadAsync(); }
        catch (Exception e)
        {
            MessageBox.Show(this, $"Không đọc được thiết bị: {e.Message}", "DTool", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var editor = new EditorWindow(existing, now) { Owner = this };
        if (editor.ShowDialog() != true || editor.Result is not { } logic) return;

        var logics = _controller.Logics.ToList();
        var index = logics.FindIndex(l => l.Id == logic.Id);
        if (index >= 0) logics[index] = logic;
        else logics.Add(logic);
        Save(logics);
        List.SelectedItem = _controller.Logics.FirstOrDefault(l => l.Id == logic.Id);
    }

    void Move(int step)
    {
        if (Selected is not { } logic) return;
        var logics = _controller.Logics.ToList();
        var from = logics.IndexOf(logic);
        var to = from + step;
        if (to < 0 || to >= logics.Count) return;
        (logics[from], logics[to]) = (logics[to], logics[from]);
        Save(logics);
    }

    async void OnAdd(object sender, RoutedEventArgs e) => await EditAsync(null);

    async void OnEdit(object sender, RoutedEventArgs e) => await EditAsync(Selected);

    async void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Bấm đúp vào chỗ trống hoặc thanh cuộn thì không mở cửa sổ sửa.
        if (ItemsControl.ContainerFromElement(List, (DependencyObject)e.OriginalSource) is ListBoxItem && Selected is { } logic) await EditAsync(logic);
    }

    void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } logic) return;
        if (MessageBox.Show(this, $"Xóa \"{logic.Name}\"?", "DTool", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
            Save([.. _controller.Logics.Where(l => l.Id != logic.Id)]);
    }

    void OnUp(object sender, RoutedEventArgs e) => Move(-1);

    void OnDown(object sender, RoutedEventArgs e) => Move(1);

    void OnSelect(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    void OnAutostart(object sender, RoutedEventArgs e)
    {
        try { Autostart.Enabled = StartWithWindows.IsChecked == true; }
        catch (Exception error)
        {
            StartWithWindows.IsChecked = Autostart.Enabled;
            MessageBox.Show(this, $"Không đổi được: {error.Message}", "DTool", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
