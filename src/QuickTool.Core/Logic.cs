using System.Text.Json.Serialization;

namespace QuickTool;

/// <summary>Một thay đổi trong logic: đặt cài đặt <paramref name="Setting"/> thành <paramref name="Value"/>.</summary>
/// <param name="Name">Tên cài đặt lúc lưu, để còn hiển thị khi thiết bị đang rút.</param>
/// <param name="Label">Tên đầy đủ của giá trị lúc lưu, để hiển thị và để tìm lại thiết bị khi mã của nó thay đổi.</param>
public sealed record Step(string Setting, string Value, string Name, string Label)
{
    public static Step From(Setting setting, string value) =>
        new(setting.Id, value, setting.Name, setting.Options.FirstOrDefault(o => o.Value == value)?.FullName ?? setting.TextOf(value));
}

/// <summary>Một logic do người dùng đặt: bấm một lần để đổi nhiều cài đặt, bấm lần nữa để trả lại như trước.</summary>
public sealed record Logic(string Id, string Name, IReadOnlyList<Step> Steps)
{
    public const string IdPrefix = "logic:", DefaultGlyph = "\uE945";

    public string Glyph { get; init; } = DefaultGlyph;

    public static string NewId() => IdPrefix + Guid.NewGuid().ToString("N");

    /// <summary>Mô tả ngắn các việc logic sẽ làm.</summary>
    [JsonIgnore]
    public string Description => string.Join(" · ", Steps.Select(s => $"{s.Name}: {s.Label}"));

    /// <summary>Tên gợi ý khi người dùng không đặt tên.</summary>
    public static string SuggestName(IEnumerable<Step> steps) =>
        string.Join(" + ", steps.Take(3).Select(s => s.Label is "Bật" ? s.Name : s.Label is "Tắt" ? $"Tắt {s.Name}" : ShortLabel(s.Label)));

    // "Headphones (Logitech G Pro)" thành "Headphones".
    static string ShortLabel(string label) => label.IndexOf(" (", StringComparison.Ordinal) is > 0 and var open ? label[..open] : label;
}
