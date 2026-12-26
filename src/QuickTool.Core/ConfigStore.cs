using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickTool;

/// <param name="Warning">Điều cần báo cho người dùng, ví dụ file cũ bị hỏng.</param>
public sealed record LoadedConfig(Config Config, string? Warning);

/// <summary>Đọc và ghi cấu hình trong thư mục dữ liệu của QuickTool.</summary>
public sealed class ConfigStore(string folder)
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Giữ nguyên tiếng Việt và dấu +, để người dùng đọc được file. File này không bao giờ nằm trong trang web.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    readonly string _path = Path.Combine(folder, "config.json");

    /// <summary>File của bản 0.2, chỉ có logic đổi HDR và âm thanh.</summary>
    readonly string _oldPath = Path.Combine(folder, "logics.json");

    /// <summary>Đọc cấu hình, hoặc chuyển từ bản 0.2 sang. File hỏng được đổi tên để giữ lại.</summary>
    public LoadedConfig Load()
    {
        if (Read<Config>(_path, out var broken) is { } config) return new LoadedConfig(config, null);
        if (broken is not null) return new LoadedConfig(new Config(), $"File cấu hình bị hỏng. QuickTool dùng lại cấu hình ban đầu và giữ file cũ tại {broken}");

        // Không xóa logics.json, để còn quay lại bản 0.2 được.
        var old = Read<OldLogics.File>(_oldPath, out broken);
        return new LoadedConfig(new Config { Logics = OldLogics.Convert(old) },
            broken is null ? null : $"Không đọc được logic của bản 0.2. File cũ được giữ tại {broken}");
    }

    public void Save(Config config)
    {
        Directory.CreateDirectory(folder);
        // Ghi ra file tạm trước, để mất điện giữa chừng không làm hỏng file đang dùng.
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, Options));
        File.Move(temp, _path, overwrite: true);
    }

    static T? Read<T>(string path, out string? brokenCopy) where T : class
    {
        brokenCopy = null;
        if (!File.Exists(path)) return null;
        try
        {
            if (JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) is { } value) return value;
        }
        catch (JsonException) { }

        brokenCopy = $"{path}.hong-{DateTime.Now:yyyyMMdd-HHmmss}";
        File.Move(path, brokenCopy, overwrite: true);
        return null;
    }
}
