using System.Windows;
using System.Windows.Controls;

namespace DTool;

/// <summary>Thêm hoặc sửa một logic.</summary>
public partial class EditorWindow : Window
{
    sealed record Choice<T>(string Text, T Value);

    readonly string _id;

    public Logic? Result { get; private set; }

    public EditorWindow(Logic? existing, SystemSnapshot now)
    {
        InitializeComponent();
        _id = existing?.Id ?? Logic.NewId();
        Title = existing is null ? "Thêm logic" : "Sửa logic";
        NameBox.Text = existing?.Name ?? "";

        List<Choice<HdrStep>> displays = [.. now.Displays.Where(d => d.HdrSupported)
            .Select(d => new Choice<HdrStep>(d.Name, new HdrStep(HdrAction.Toggle, d.DevicePath, d.Name)))];
        // Giữ thiết bị đã chọn trong danh sách kể cả khi đang rút, để sửa tên không làm mất nó.
        if (existing?.Hdr is { } hdr && displays.All(d => d.Value.DevicePath != hdr.DevicePath))
            displays.Add(new($"{hdr.DisplayName} (chưa kết nối)", hdr));
        DisplayBox.ItemsSource = displays;
        DisplayBox.SelectedItem = displays.FirstOrDefault(d => d.Value.DevicePath == existing?.Hdr?.DevicePath) ?? displays.FirstOrDefault();

        List<Choice<HdrAction?>> actions = [new("Không đổi", null)];
        if (displays.Count > 0) actions.AddRange([new("Bật/tắt (đảo trạng thái)", HdrAction.Toggle), new("Luôn bật", HdrAction.On), new("Luôn tắt", HdrAction.Off)]);
        else actions[0] = new("Không có màn hình hỗ trợ HDR", null);
        HdrBox.ItemsSource = actions;
        HdrBox.SelectedItem = actions.First(a => a.Value == existing?.Hdr?.Action);

        List<Choice<AudioStep?>> outputs = [new("Không đổi", null), .. now.Outputs.Select(o => new Choice<AudioStep?>(o.Name, new AudioStep(o.Id, o.Name)))];
        if (existing?.Audio is { } audio && outputs.All(o => o.Value?.DeviceId != audio.DeviceId))
            outputs.Add(new($"{audio.DeviceName} (chưa kết nối)", audio));
        AudioBox.ItemsSource = outputs;
        AudioBox.SelectedItem = outputs.First(o => o.Value?.DeviceId == existing?.Audio?.DeviceId);

        Loaded += (_, _) => NameBox.Focus();
    }

    HdrAction? SelectedAction => (HdrBox.SelectedItem as Choice<HdrAction?>)?.Value;

    // Chỉ hỏi màn hình khi có từ hai màn hình trở lên để chọn.
    void OnHdrChanged(object sender, SelectionChangedEventArgs e) =>
        DisplayPanel.Visibility = SelectedAction is not null && DisplayBox.Items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

    void OnSave(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var hdr = SelectedAction is { } action && DisplayBox.SelectedItem is Choice<HdrStep> display ? display.Value with { Action = action } : null;
        var audio = (AudioBox.SelectedItem as Choice<AudioStep?>)?.Value;

        if (name.Length == 0) { ShowProblem("Hãy đặt tên cho logic.", NameBox); return; }
        if (hdr is null && audio is null) { ShowProblem("Hãy chọn ít nhất một thay đổi: HDR hoặc âm thanh.", HdrBox); return; }

        Result = new Logic(_id, name, hdr, audio);
        DialogResult = true;
    }

    void ShowProblem(string text, Control field)
    {
        Problem.Text = text;
        Problem.Visibility = Visibility.Visible;
        field.Focus();
    }
}
