using System.Windows;

namespace DTool;

/// <summary>Tham số dòng lệnh.</summary>
/// <param name="Background">Chỉ hiện biểu tượng khay, không mở bảng nút. Windows dùng khi tự mở DTool lúc đăng nhập.</param>
/// <param name="Run">Mã của cài đặt hoặc logic cần chạy, dùng cho lối tắt ngoài desktop.</param>
/// <param name="Demo">Dùng máy giả để xem thử giao diện, không đổi gì trên máy thật.</param>
sealed record StartOptions(bool Background, string? Run, bool Demo)
{
    public const string BackgroundArgument = "--background", RunArgument = "--run", DemoArgument = "--demo";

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
        using var instance = new OneInstance(options.Demo ? "DTool.Demo" : "DTool.App");
        if (!instance.Claim())
        {
            // Gửi lệnh cho bản đang chạy trước khi nạp giao diện, để lối tắt chạy ngay.
            var command = options.Run is { } id ? OneInstance.RunCommand + id : options.Background ? "" : OneInstance.ShowCommand;
            switch (instance.Send(command))
            {
                case SendResult.Done: return 0;
                case SendResult.NoAnswer:
                    MessageBox.Show("Một bản DTool khác đang chạy nhưng không trả lời.\n\nHãy bấm chuột phải vào biểu tượng của nó cạnh đồng hồ, chọn Thoát DTool, rồi mở lại.",
                        "DTool", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return 1;
                case SendResult.Replaced: break; // Bản kia khác phiên bản và vừa tự thoát để nhường chỗ.
            }
        }
        var app = new App(options, instance);
        app.InitializeComponent();
        return app.Run();
    }
}
