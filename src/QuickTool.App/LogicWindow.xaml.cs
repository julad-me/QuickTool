using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace QuickTool;

/// <summary>Một cài đặt trong cửa sổ sửa logic.</summary>
public sealed class StepRow : Observable, IHasKind
{
    public Setting Setting { get; }
    public string Name => Setting.Name;
    public SettingKind Kind => Setting.Kind;

    /// <summary>Logic có đổi cài đặt này không.</summary>
    public bool IsIncluded { get; set => Set(ref field, value); }

    /// <summary>Giá trị logic sẽ đặt. Người dùng đã chỉnh thì chắc chắn muốn dùng, nên tự đánh dấu luôn.</summary>
    public string? Value
    {
        get;
        set
        {
            if (field == value || value is null) return;
            Set(ref field, value);
            Set(ref _text, Setting.TextOf(value), nameof(ValueText));
            IsIncluded = true;
        }
    }

    public string ValueText => _text;
    string _text;

    public bool IsOn { get => Value == Setting.On; set => Value = value ? Setting.On : Setting.Off; }

    public double Number
    {
        get => Setting.TryNumber(Value, out var number) ? number : Setting.Min;
        set => Value = Math.Round(value).ToString(CultureInfo.InvariantCulture);
    }

    public StepRow(Setting setting, string? value, bool included)
    {
        Setting = setting;
        _text = setting.TextOf(value);
        Value = value;
        IsIncluded = included;
    }

    /// <summary>Hàng cho một bước mà thiết bị đang không có trên máy. Giữ nguyên bước đó, để sửa tên logic không làm mất nó.</summary>
    public static StepRow Missing(Step step) => new(
        new Setting(step.Setting, step.Name + " (chưa kết nối)", SettingKind.Choice, default, "", _ => { }) { Options = [new Option(step.Value, step.Label)] },
        step.Value, true)
    { Kept = step };

    public Step? Kept { get; private init; }

    public Step ToStep() => Kept ?? Step.From(Setting, Value!);
}

/// <summary>Tạo hoặc sửa một logic.</summary>
public partial class LogicWindow : Window
{
    static readonly string[] Choices =
        [Logic.DefaultGlyph, "\uE7FC", "\uE8B2", "\uE8D6", "\uE7F6", "\uE720", "\uE706", "\uE708", "\uE7F4", "\uE821", "\uE774", "\uE734"];

    readonly App _app;
    readonly Logic? _existing;
    readonly List<StepRow> _rows;

    public LogicWindow(App app, Logic? existing)
    {
        InitializeComponent();
        (_app, _existing) = (app, existing);
        Title = existing is null ? "Tạo logic" : "Sửa logic";
        PinIt.IsChecked = existing is null || app.Controller.Config.Pinned.Contains(existing.Id);
        NameBox.Text = existing?.Name ?? "";
        Glyphs.ItemsSource = existing is null || Choices.Contains(existing.Glyph) ? Choices : [existing.Glyph, .. Choices];
        Glyphs.SelectedItem = existing?.Glyph ?? Logic.DefaultGlyph;

        var settings = app.Controller.Settings
            .Where(s => s.Kind != SettingKind.Action && s.Value is not null && (s.Kind != SettingKind.Choice || s.Options.Count > 1)).ToList();
        var steps = existing?.Steps.ToDictionary(s => s.Setting) ?? [];
        var preselected = existing is null ? Preselect(settings) : [];
        _rows =
        [
            .. steps.Values.Where(s => !CanEdit(settings, s)).Select(StepRow.Missing),
            .. settings.Where(s => !steps.TryGetValue(s.Id, out var step) || CanEdit(settings, step))
                .Select(s => steps.TryGetValue(s.Id, out var step) ? new StepRow(s, step.Value, true) : new StepRow(s, s.Value, preselected.Contains(s.Id)))
                // Những gì hay dùng nhất và những gì đang được chọn nằm trên cùng.
                .OrderByDescending(r => r.IsIncluded).ThenByDescending(r => r.Setting.InMenu).ThenBy(r => r.Setting.Group),
        ];
        foreach (var row in _rows) row.PropertyChanged += (_, _) => ShowSuggestion();
        Rows.ItemsSource = _rows;
        ShowSuggestion();
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>Chọn sẵn những gì người dùng vừa đổi qua QuickTool. Chưa đổi gì thì chọn HDR và đầu ra âm thanh.</summary>
    HashSet<string> Preselect(List<Setting> settings)
    {
        var recent = settings.Select(s => s.Id).Where(_app.Controller.RecentlyChanged.Contains).ToHashSet();
        return recent.Count > 0 ? recent : [.. settings.Where(s => s.InMenu).Select(s => s.Id)];
    }

    static bool CanEdit(List<Setting> settings, Step step) =>
        settings.FirstOrDefault(s => s.Id == step.Setting) is { } setting && (setting.Kind != SettingKind.Choice || setting.Options.Any(o => o.Value == step.Value));

    List<Step> Steps => [.. _rows.Where(r => r.IsIncluded).Select(r => r.ToStep())];

    void ShowSuggestion()
    {
        var name = Logic.SuggestName(Steps);
        Suggestion.Text = name.Length > 0 ? name : "Tên logic";
        Suggestion.Visibility = NameBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
    }

    void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (_rows is not null) ShowSuggestion();
    }

    void OnSave(object sender, RoutedEventArgs e)
    {
        var steps = Steps;
        if (steps.Count == 0)
        {
            Problem.Text = "Hãy đánh dấu ít nhất một thay đổi.";
            return;
        }
        var name = NameBox.Text.Trim();
        var logic = new Logic(_existing?.Id ?? Logic.NewId(), name.Length > 0 ? name : Logic.SuggestName(steps), steps) { Glyph = (string)Glyphs.SelectedItem };
        if (!_app.TrySave(_app.Controller.Config.Put(logic).Pin(logic.Id, PinIt.IsChecked == true))) return;
        _app.Controller.RecentlyChanged.Clear();
        Close();
        if (_existing is null) _app.Panel.ShowNow();
    }

    void OnCancel(object sender, RoutedEventArgs e) => Close();
}
