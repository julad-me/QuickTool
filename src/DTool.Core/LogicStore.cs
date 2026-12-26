using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace DTool;

/// <summary>Đọc và ghi danh sách logic trong một file JSON.</summary>
public sealed class LogicStore(string path)
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    sealed record Document(int Version, List<Logic> Logics);

    public string Path => path;

    /// <summary>Trả về null khi chưa có file. File hỏng được đổi tên để giữ lại, và <paramref name="brokenCopy"/> cho biết tên mới.</summary>
    public List<Logic>? Load(out string? brokenCopy)
    {
        brokenCopy = null;
        if (!File.Exists(path)) return null;
        try
        {
            var logics = JsonSerializer.Deserialize<Document>(File.ReadAllText(path), Options)?.Logics;
            if (logics is not null && logics.All(l => l is { Id: not null, Name: not null })) return logics;
        }
        catch (JsonException) { }

        brokenCopy = $"{path}.hong-{DateTime.Now:yyyyMMdd-HHmmss}";
        File.Move(path, brokenCopy, overwrite: true);
        return null;
    }

    public void Save(IEnumerable<Logic> logics)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        // Ghi ra file tạm trước, để mất điện giữa chừng không làm hỏng file đang dùng.
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new Document(1, [.. logics]), Options));
        File.Move(temp, path, overwrite: true);
    }
}
