using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;

namespace QuickTool.Tests;

/// <summary>Bản QuickTool.exe đã đóng gói, đang chạy và được điều khiển bằng chuột và bàn phím như một người dùng.</summary>
sealed class RunningApp : IDisposable
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>Đường dẫn tới QuickTool.exe cần kiểm tra.</summary>
    public static string? ExePath => Environment.GetEnvironmentVariable("QUICKTOOL_EXE");

    readonly Process _process;
    readonly bool _demo;

    /// <summary>Nơi app này giữ cấu hình và nhật ký lỗi.</summary>
    readonly string _dataFolder;

    public RunningApp(bool demo, string? config = null)
    {
        _demo = demo;
        _dataFolder = demo ? Path.Combine(Path.GetTempPath(), "QuickTool-demo") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickTool");
        if (Directory.Exists(_dataFolder)) Directory.Delete(_dataFolder, true);
        if (config is not null)
        {
            Directory.CreateDirectory(_dataFolder);
            File.WriteAllText(ConfigPath, config);
        }
        _process = Start();
    }

    string ConfigPath => Path.Combine(_dataFolder, "config.json");

    public string Config => File.Exists(ConfigPath) ? File.ReadAllText(ConfigPath) : "";

    /// <summary>Mở QuickTool.exe thêm một lần, như khi người dùng bấm vào lối tắt.</summary>
    public Process Start(string arguments = "") => Process.Start(ExePath!, (_demo ? "--demo " : "") + arguments);

    /// <summary>Các cửa sổ và menu đang mở của app.</summary>
    IEnumerable<AutomationElement> Windows => AutomationElement.RootElement
        .FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, _process.Id)).Cast<AutomationElement>();

    public AutomationElement Window(string title) => WaitFor($"cửa sổ {title}", () => Windows.FirstOrDefault(w => w.Current.Name == title));

    public AutomationElement MenuItem(string name) => WaitFor($"mục {name} trong menu", () => Windows
        .Select(w => w.FindFirst(TreeScope.Descendants, new AndCondition(Named(name), OfType(ControlType.MenuItem)))).FirstOrDefault(e => e is not null));

    /// <summary>
    /// Biểu tượng nằm hẳn trên taskbar. Tên của nó là dòng chữ hiện ra khi rê chuột vào, dạng "HDR: Bật".
    /// Taskbar không đổi tên này theo trạng thái mới, nên chỉ so phần đầu.
    /// </summary>
    public static AutomationElement TrayIcon(string name) => WaitFor($"biểu tượng {name} trên taskbar", () => AutomationElement.RootElement
        .FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"))?
        .FindAll(TreeScope.Descendants, OfType(ControlType.Button)).Cast<AutomationElement>()
        .FirstOrDefault(e => e.Current.Name == name || e.Current.Name.StartsWith(name + ":", StringComparison.Ordinal)));

    /// <summary>Chờ dòng báo ở cạnh dưới màn hình hiện chữ này.</summary>
    public void WaitForNotice(string text) => WaitFor($"dòng báo {text}", () => Windows
        .FirstOrDefault(w => w.Current.Name == "QuickTool thông báo")?.FindFirst(TreeScope.Descendants, Named(text)));

    /// <summary>Tìm theo tên mà trình đọc màn hình sẽ đọc.</summary>
    public static AutomationElement Find(AutomationElement window, string name, ControlType? type = null) => WaitFor(name, () => window
        .FindAll(TreeScope.Descendants, Named(name)).Cast<AutomationElement>()
        .FirstOrDefault(e => type is null ? e.Current.ControlType != ControlType.Text : Equals(e.Current.ControlType, type)));

    static PropertyCondition Named(string name) => new(AutomationElement.NameProperty, name);

    static PropertyCondition OfType(ControlType type) => new(AutomationElement.ControlTypeProperty, type);

    /// <summary>Bấm chuột vào giữa một phần tử.</summary>
    public static void Click(AutomationElement element, bool right = false)
    {
        // Bảng nút trượt lên khi mở, nên chờ phần tử đứng yên rồi mới bấm.
        var box = System.Windows.Rect.Empty;
        while (box != element.Current.BoundingRectangle)
        {
            box = element.Current.BoundingRectangle;
            Thread.Sleep(80);
        }
        Cursor.Position = new Point((int)(box.X + box.Width / 2), (int)(box.Y + box.Height / 2));
        mouse_event(right ? 0x8u : 0x2u, 0, 0, 0, 0);
        mouse_event(right ? 0x10u : 0x4u, 0, 0, 0, 0);
    }

    public static bool IsOn(AutomationElement element) =>
        ((TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.On;

    /// <param name="keys">Theo cách viết của <see cref="SendKeys"/>.</param>
    public static void Type(string keys) => SendKeys.SendWait(keys);

    public static void WaitUntil(string what, Func<bool> condition) => WaitFor(what, () => condition() ? new object() : null);

    static T WaitFor<T>(string what, Func<T?> find) where T : class
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try { if (find() is { } found) return found; }
            catch (ElementNotAvailableException) { } // Cửa sổ vừa đóng hoặc nút vừa được vẽ lại.
            if (clock.Elapsed > Patience)
            {
                Screenshot("loi " + string.Concat(what.Split(Path.GetInvalidFileNameChars())));
                throw new TimeoutException($"Chờ {Patience.TotalSeconds} giây mà không thấy: {what}");
            }
            Thread.Sleep(100);
        }
    }

    /// <summary>Chụp cả màn hình vào thư mục QUICKTOOL_SCREENSHOTS, nếu có đặt.</summary>
    /// <param name="keepCursor">Để nguyên con trỏ. Bình thường nó được đưa ra góc, để không có nút nào đổi màu vì đang bị rê chuột.</param>
    public static void Screenshot(string name, bool keepCursor = false)
    {
        if (Environment.GetEnvironmentVariable("QUICKTOOL_SCREENSHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        if (!keepCursor) Cursor.Position = new Point(0, 0);
        Thread.Sleep(600); // Chờ hiệu ứng mở cửa sổ chạy xong.
        var area = Screen.PrimaryScreen!.Bounds;
        using var image = new Bitmap(area.Width, area.Height);
        using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(area.Location, Point.Empty, area.Size);
        image.Save(Path.Combine(folder, name + ".png"));
    }

    /// <summary>Đóng app. Test nào cũng hỏng nếu app đã ghi lỗi ngoài dự kiến.</summary>
    public void Dispose()
    {
        _process.Kill();
        _process.WaitForExit();
        _process.Dispose();
        var log = Path.Combine(_dataFolder, "loi.txt");
        if (File.Exists(log)) throw new InvalidOperationException("QuickTool đã ghi lỗi:\n" + File.ReadAllText(log));
    }

    [DllImport("user32.dll")]
    static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);
}
