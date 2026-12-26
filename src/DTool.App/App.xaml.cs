using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace DTool;

/// <summary>Nối các phần lại với nhau: biểu tượng khay, bảng nút, phím tắt, các cửa sổ và lệnh từ dòng lệnh.</summary>
public partial class App : Application
{
    readonly StartOptions _options;
    readonly OneInstance _instance;
    readonly string _dataFolder;
    readonly HashSet<string> _reported = [];
    readonly HostWindow _host = new();
    readonly DispatcherTimer _watchPinned = new() { Interval = TimeSpan.FromSeconds(3) }, _afterSystemChange = new() { Interval = TimeSpan.FromMilliseconds(300) };
    OsdWindow? _osd;
    SettingsWindow? _settings;
    LogicWindow? _editor;

    public Controller Controller { get; }
    public PanelWindow Panel { get; private set; } = null!;
    public Tray Tray { get; private set; } = null!;

    internal App(StartOptions options, OneInstance instance)
    {
        (_options, _instance) = (options, instance);
        _dataFolder = Path.Combine(options.Demo ? Path.GetTempPath() : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), options.Demo ? "DTool-demo" : "DTool");
        Controller = new Controller(new SettingsHub(options.Demo ? Demo.Sources : WindowsSettings.Sources, error => Log(error)), new ConfigStore(_dataFolder))
        {
            AskToKeep = KeepWindow.AskAsync,
        };
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, error) =>
        {
            error.Handled = true;
            if (Log(error.Exception)) Report(Outcome.Error("DTool có lỗi ngoài dự kiến", error.Exception.Message));
        };

        var warning = Controller.Load();
        Panel = new PanelWindow(this);
        Tray = new Tray(this, _host);
        _host.HotkeyPressed += Run;
        _instance.Listen(command => Dispatcher.BeginInvoke(() => Handle(command)), () => Dispatcher.BeginInvoke(Shutdown));
        if (!_options.Demo) Autostart.RefreshPath();
        WatchPinned();

        // Chờ một chút để bảng mở ra là có đủ nút, nhưng không để một thiết bị trả lời chậm giữ cả bảng lại.
        var firstRead = Controller.RefreshAsync();
        await Task.WhenAny(firstRead, Task.Delay(700));
        var taken = _host.SetHotkeys(Controller.Config.Hotkeys);
        if (_options.Run is { } id)
        {
            await firstRead;
            Run(id);
        }
        else if (!_options.Background)
        {
            Panel.ShowNow();
        }

        if (warning is not null) Report(Outcome.Error("DTool", warning));
        else if (taken.Count > 0) Report(Outcome.Error("Phím tắt đang bị app khác dùng", string.Join(", ", taken.Select(t => $"{Controller.Config.Hotkeys[t]} ({NameOf(t)})"))));
    }

    /// <summary>Biểu tượng riêng phải đúng trạng thái cả khi cài đặt bị đổi ở nơi khác. Chỉ đọc lại những gì đang ghim.</summary>
    void WatchPinned()
    {
        async void Refresh()
        {
            var config = Controller.Config;
            if (config.Pinned.Count == 0 || Panel.IsVisible) return;
            await Controller.RefreshAsync([.. config.Pinned, .. config.Logics.Where(l => config.Pinned.Contains(l.Id)).SelectMany(l => l.Steps).Select(s => s.Setting)]);
        }
        _watchPinned.Tick += (_, _) => Refresh();
        _watchPinned.Start();
        // Windows báo nhiều lần cho cùng một thay đổi, nên gom lại.
        _host.SystemChanged += () => { _afterSystemChange.Stop(); _afterSystemChange.Start(); };
        _afterSystemChange.Tick += (_, _) => { _afterSystemChange.Stop(); Refresh(); };
    }

    void Handle(string command)
    {
        if (command == OneInstance.ShowCommand) Panel.ShowNow();
        else if (command.StartsWith(OneInstance.RunCommand, StringComparison.Ordinal)) Run(command[OneInstance.RunCommand.Length..]);
    }

    void Run(string id)
    {
        if (id == Config.PanelId) Panel.Toggle();
        else RunAndReport(id);
    }

    public async void RunAndReport(string id) => Report(await Controller.RunAsync(id));

    public async void SetAndReport(string id, string value) => Report(await Controller.SetAsync(id, value));

    public void Report(Outcome outcome) => (_osd ??= new OsdWindow()).Show(outcome);

    /// <summary>Lưu cấu hình, và báo cho người dùng nếu không ghi được file.</summary>
    public bool TrySave(Config config)
    {
        try
        {
            Controller.Save(config);
            _host.SetHotkeys(config.Hotkeys);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Report(Outcome.Error("Không lưu được", e.Message));
            return false;
        }
    }

    public bool TrySetAutostart(bool enabled)
    {
        try
        {
            if (!_options.Demo) Autostart.Enabled = enabled;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Report(Outcome.Error("Không đổi được", e.Message));
            return false;
        }
    }

    public void ShowSettings()
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow(this);
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show();
        }
        if (_settings.WindowState == WindowState.Minimized) _settings.WindowState = WindowState.Normal;
        _settings.Activate();
    }

    /// <summary>Sửa một logic, hoặc tạo logic mới từ trạng thái hiện tại nếu <paramref name="logic"/> là null.</summary>
    public void EditLogic(Logic? logic)
    {
        _editor?.Close();
        _editor = new LogicWindow(this, logic);
        _editor.Closed += (sender, _) => { if (_editor == sender) _editor = null; };
        _editor.Show();
        _editor.Activate();
    }

    public void AskHotkey(string id)
    {
        // Thả hết phím tắt trong lúc chờ, để người dùng nhấn lại được một phím đang dùng.
        _host.SetHotkeys(new Dictionary<string, string>());
        var window = new HotkeyWindow(NameOf(id), Controller.Config.Hotkeys.GetValueOrDefault(id), hotkey =>
        {
            var config = Controller.Config.Bind(id, hotkey);
            if (_host.SetHotkeys(config.Hotkeys).Contains(id))
            {
                _host.SetHotkeys(new Dictionary<string, string>());
                return false;
            }
            return TrySave(config);
        });
        window.Closed += (_, _) => _host.SetHotkeys(Controller.Config.Hotkeys);
        window.Show();
    }

    public void CreateShortcut(string id)
    {
        var glyph = Controller.FindLogic(id)?.Glyph ?? Controller.Find(id)?.Glyph ?? "";
        try
        {
            DesktopShortcut.Create(id, NameOf(id), glyph, Path.Combine(_dataFolder, "icons"));
            Report(new Outcome(glyph, NameOf(id), "Đã tạo lối tắt ngoài desktop"));
        }
        catch (Exception e) { Report(Outcome.Error("Không tạo được lối tắt", e.Message)); }
    }

    public string NameOf(string id) =>
        id == Config.PanelId ? "Mở bảng nút" : Controller.FindLogic(id)?.Name ?? Controller.Find(id)?.Name ?? "Cài đặt đang không có trên máy";

    protected override void OnExit(ExitEventArgs e)
    {
        Tray?.Dispose();
        _host.Dispose();
        base.OnExit(e);
    }

    /// <summary>Ghi lỗi vào file. Lỗi khi vẽ hoặc khi đọc cài đặt có thể lặp liên tục, nên mỗi lỗi chỉ ghi một lần. Trả về true nếu là lỗi mới.</summary>
    bool Log(Exception error)
    {
        lock (_reported)
        {
            if (!_reported.Add(error.GetType() + error.Message)) return false;
            try
            {
                Directory.CreateDirectory(_dataFolder);
                File.AppendAllText(Path.Combine(_dataFolder, "loi.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{error}\n\n");
            }
            catch (IOException) { } // Không ghi được nhật ký thì vẫn phải chạy tiếp.
            return true;
        }
    }
}
