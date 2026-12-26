using System.IO;
using System.Windows;

namespace DTool;

public partial class App : Application
{
    /// <summary>Tham số khi Windows tự mở DTool lúc đăng nhập: chỉ hiện biểu tượng khay.</summary>
    public const string BackgroundArgument = "--background";

    static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DTool");

    readonly HashSet<string> _reported = [];
    Mutex? _single;
    EventWaitHandle? _showRequest;
    Tray? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var background = e.Args.Contains(BackgroundArgument);

        _single = new Mutex(true, @"Local\DTool.App", out var first);
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DTool.App.Show");
        if (!first)
        {
            // DTool đang chạy: nhờ bản đó mở cửa sổ rồi thoát.
            if (!background) _showRequest.Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, error) =>
        {
            error.Handled = true;
            // Lỗi khi vẽ hoặc gõ phím có thể lặp lại liên tục, nên mỗi lỗi chỉ ghi và báo một lần.
            if (!_reported.Add(error.Exception.GetType() + error.Exception.Message)) return;
            WriteLog(error.Exception);
            _tray?.ShowError($"Có lỗi ngoài dự kiến: {error.Exception.Message}");
        };

        var controller = new Controller(new WindowsSettings(), new LogicStore(Path.Combine(DataFolder, "logics.json")));
        _tray = new Tray(controller);
        ThreadPool.RegisterWaitForSingleObject(_showRequest, (_, _) => Dispatcher.BeginInvoke(_tray.ShowSettings), null, Timeout.Infinite, false);
        Autostart.RefreshPath();
        _ = StartAsync(controller, _tray, background);
    }

    static async Task StartAsync(Controller controller, Tray tray, bool background)
    {
        if (await controller.LoadAsync() is { } warning) tray.ShowError(warning);
        if (!background) tray.ShowSettings();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }

    static void WriteLog(Exception error)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.AppendAllText(Path.Combine(DataFolder, "loi.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{error}\n\n");
        }
        catch (IOException) { } // Không ghi được nhật ký thì vẫn phải chạy tiếp.
    }
}
