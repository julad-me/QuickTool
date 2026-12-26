using System.IO;

namespace QuickTool;

/// <summary>
/// Tới hết bản 0.3.0, app có tên DTool. Lần đầu mở bản mang tên mới, lớp này nhận lại những gì người dùng đã thiết lập,
/// để họ không phải làm lại. Đây là chỗ duy nhất trong app còn giữ tên cũ.
/// </summary>
static class OldName
{
    const string Name = "DTool", ExeName = Name + ".exe";

    /// <param name="folder">Thư mục dữ liệu của app này.</param>
    /// <returns>Điều người dùng phải làm trước, hoặc null nếu đã xong hay không có gì để nhận.</returns>
    public static string? TakeOver(string folder)
    {
        // Bản cũ còn chạy thì vẫn chiếm phím tắt và hiện biểu tượng riêng, nên bảo nó thoát trước.
        using (var old = new OneInstance(Name + ".App"))
        {
            if (!old.Claim() && old.Send("") != SendResult.Replaced)
                return $"Bản cũ tên {Name} đang chạy nhưng không trả lời.\n\nHãy bấm chuột phải vào biểu tượng của nó cạnh đồng hồ, chọn Thoát {Name}, rồi mở lại QuickTool.";
        }
        Autostart.TakeOver(Name);

        var oldFolder = Path.Combine(Path.GetDirectoryName(folder)!, Name);
        if (!Directory.Exists(oldFolder) || Directory.Exists(folder)) return null;
        // Chưa chuyển được thì dừng luôn. Nếu chạy tiếp, app sẽ lưu cấu hình trống và lần sau không nhận lại dữ liệu cũ nữa.
        try { Directory.Move(oldFolder, folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Chưa nhận lại được cấu hình cũ: {e.Message}\n\nHãy đóng mọi cửa sổ đang mở thư mục {oldFolder}, rồi mở lại QuickTool.";
        }
        DesktopShortcut.TakeOver(ExeName, oldFolder, folder);
        return null;
    }

    /// <summary>Người dùng từng đưa biểu tượng này của bản cũ ra hẳn taskbar.</summary>
    public static bool IconWasVisible(ushort id) => TaskbarCorner.WasVisible(id, ExeName);
}
