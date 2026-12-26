using System.IO;
using System.Windows;

namespace QuickTool;

/// <summary>Tham số dòng lệnh.</summary>
/// <param name="Background">Chỉ hiện biểu tượng khay, không mở bảng nút. Windows dùng khi tự mở QuickTool lúc đăng nhập.</param>
/// <param name="Run">Mã của cài đặt hoặc logic cần chạy, dùng cho lối tắt ngoài desktop.</param>
/// <param name="Demo">Dùng máy giả để xem thử giao diện, không đổi gì trên máy thật.</param>
sealed record StartOptions(bool Background, string? Run, bool Demo)
{
    public const string BackgroundArgument = "--background", RunArgument = "--run", DemoArgument = "--demo";

    /// <summary>Nơi giữ cấu hình, biểu tượng của các lối tắt và nhật ký lỗi.</summary>
    public string DataFolder => Demo
        ? Path.Combine(Path.GetTempPath(), "QuickTool-demo")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickTool");

    public static StartOptions Parse(string[] args)
    {
        var run = Array.IndexOf(args, RunArgument);
        return new StartOptions(args.Contains(BackgroundArgument), run >= 0 && run + 1 < args.Length ? args[run + 1] : null, args.Contains(DemoArgument));
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var options = StartOptions.Parse(args);
        using var instance = new OneInstance(options.Demo ? "QuickTool.Demo" : "QuickTool.App");
        if (!instance.Claim())
        {
            // Gửi lệnh cho bản đang chạy trước khi nạp giao diện, để lối tắt chạy ngay.
            var command = options.Run is { } id ? OneInstance.RunCommand + id : options.Background ? "" : OneInstance.ShowCommand;
            switch (instance.Send(command))
            {
                case SendResult.Done: return 0;
                case SendResult.NoAnswer:
                    return Stop("Một bản QuickTool khác đang chạy nhưng không trả lời.\n\nHãy bấm chuột phải vào biểu tượng của nó cạnh đồng hồ, chọn Thoát QuickTool, rồi mở lại.");
                case SendResult.Replaced: break; // Bản kia khác phiên bản và vừa tự thoát để nhường chỗ.
            }
        }
        if (!options.Demo && OldName.TakeOver(options.DataFolder) is { } problem) return Stop(problem);

        var app = new App(options, instance);
        app.InitializeComponent();
        return app.Run();
    }

    /// <summary>Nói người dùng cần làm gì trước khi mở lại app.</summary>
    static int Stop(string problem)
    {
        MessageBox.Show(problem, "QuickTool", MessageBoxButton.OK, MessageBoxImage.Warning);
        return 1;
    }
}
