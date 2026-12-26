using System.Globalization;

namespace QuickTool;

/// <summary>Cách hiển thị và đổi một cài đặt.</summary>
public enum SettingKind
{
    /// <summary>Bật hoặc tắt. Giá trị là <see cref="Setting.On"/> hoặc <see cref="Setting.Off"/>.</summary>
    Toggle,

    /// <summary>Chọn một trong <see cref="Setting.Options"/>.</summary>
    Choice,

    /// <summary>Số nguyên từ <see cref="Setting.Min"/> đến <see cref="Setting.Max"/>.</summary>
    Range,

    /// <summary>Làm một việc rồi thôi, không có trạng thái.</summary>
    Action,
}

/// <summary>Nhóm trong bảng nút và cửa sổ cài đặt, xếp theo thứ tự khai báo.</summary>
public enum SettingGroup { Sound, Display, Connection, Power, Look, Input, Files }

/// <summary>Một lựa chọn của cài đặt dạng <see cref="SettingKind.Choice"/>.</summary>
/// <param name="Label">Tên ngắn để ghi trên nút.</param>
public sealed record Option(string Value, string Label)
{
    /// <summary>Tên đầy đủ. Dùng để tìm lại thiết bị khi Windows cấp mã mới cho nó.</summary>
    public string FullName { get; init; } = Label;

    /// <summary>Biểu tượng riêng của lựa chọn, ví dụ tai nghe hoặc loa.</summary>
    public string? Glyph { get; init; }
}

/// <summary>Đọc các cài đặt cùng loại. Chỉ trả về những cài đặt máy này có.</summary>
public delegate IEnumerable<Setting> SettingSource();

/// <summary>Một cài đặt của Windows tại thời điểm đọc.</summary>
/// <param name="Id">Tên cố định, được ghi vào file cấu hình nên không đổi sau khi phát hành.</param>
/// <param name="Glyph">Mã ký tự trong font Segoe Fluent Icons.</param>
/// <param name="Apply">Gửi lệnh đổi sang giá trị mới. Không cần tự kiểm tra kết quả, <see cref="SettingsHub"/> sẽ đọc lại.</param>
public sealed record Setting(string Id, string Name, SettingKind Kind, SettingGroup Group, string Glyph, Action<string> Apply)
{
    public const string On = "1", Off = "0";

    /// <summary>Giá trị hiện tại, hoặc null khi không đọc được.</summary>
    public string? Value { get; init; }

    public IReadOnlyList<Option> Options { get; init; } = [];
    public int Min { get; init; }
    public int Max { get; init; } = 100;
    public string Unit { get; init; } = "";

    /// <summary>Lý do lúc này không đổi được, hoặc null khi đổi được.</summary>
    public string? Problem { get; init; }

    /// <summary>Ít người cần, nên không có sẵn trong bảng nút. Người dùng tự bật trong Cài đặt.</summary>
    public bool Extra { get; init; }

    /// <summary>Hay dùng nhất, nên có luôn trong menu chuột phải.</summary>
    public bool InMenu { get; init; }

    /// <summary>Với thanh kéo: mã của nút bật/tắt đi kèm, ví dụ bật tiếng đi kèm âm lượng.</summary>
    public string? SwitchId { get; init; }

    /// <summary>Biểu tượng khi đang tắt, nếu khác lúc bật.</summary>
    public string? OffGlyph { get; init; }

    /// <summary>Đổi nhầm có thể làm mất hình, nên phải hỏi lại và tự trả về nếu không ai trả lời.</summary>
    public bool NeedsConfirm { get; init; }

    /// <summary>Danh sách lựa chọn phụ thuộc vào cài đặt này, ví dụ tần số quét phụ thuộc độ phân giải.</summary>
    public string? DependsOn { get; init; }

    /// <summary>Trong một logic, cài đặt có số nhỏ được đổi trước.</summary>
    public int ApplyOrder { get; init; } = 1;

    /// <summary>Chờ Windows đổi xong trong bao lâu.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Trang trong Cài đặt Windows có nhiều tùy chọn hơn, dạng <c>ms-settings:...</c></summary>
    public string? Page { get; init; }

    internal SettingSource? Source { get; init; }

    public bool IsOn => Kind == SettingKind.Toggle && Value == On;

    /// <summary>Giá trị sẽ đặt khi bấm một lần: đảo bật/tắt, hoặc sang lựa chọn kế tiếp. Null nếu bấm một lần không có nghĩa.</summary>
    public string? Next => Kind switch
    {
        SettingKind.Toggle => IsOn ? Off : On,
        SettingKind.Choice when Options.Count > 1 => Options[(IndexOf(Value) + 1) % Options.Count].Value,
        SettingKind.Action => "",
        _ => null,
    };

    /// <summary>Biểu tượng theo giá trị hiện tại.</summary>
    public string CurrentGlyph =>
        (Kind == SettingKind.Toggle && !IsOn ? OffGlyph : Options.FirstOrDefault(o => o.Value == Value)?.Glyph) ?? Glyph;

    public string Text => TextOf(Value);

    public string TextOf(string? value) => Kind switch
    {
        SettingKind.Action => "",
        _ when value is null => "Không rõ",
        SettingKind.Toggle => value == On ? "Bật" : "Tắt",
        SettingKind.Choice => Options.FirstOrDefault(o => o.Value == value)?.Label ?? value,
        _ => value + Unit,
    };

    /// <summary>Thanh kéo chấp nhận lệch một chút, vì nhiều thiết bị tự làm tròn.</summary>
    public bool Matches(string? a, string? b) =>
        Kind == SettingKind.Range && TryNumber(a, out var x) && TryNumber(b, out var y) ? Math.Abs(x - y) <= 2 : a == b;

    public static bool TryNumber(string? text, out int number) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);

    int IndexOf(string? value)
    {
        for (var i = 0; i < Options.Count; i++)
        {
            if (Options[i].Value == value) return i;
        }
        return -1;
    }
}
