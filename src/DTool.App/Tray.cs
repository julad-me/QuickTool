using System.Windows;
using Forms = System.Windows.Forms;

namespace DTool;

/// <summary>Biểu tượng ở khay: chuột phải mở menu logic, chuột trái mở bảng nút.</summary>
sealed class Tray : IDisposable
{
    readonly Controller _controller;
    readonly Forms.NotifyIcon _icon;
    readonly Forms.ContextMenuStrip _menu = new() { ShowItemToolTips = true };
    readonly Flyout _flyout;
    SettingsWindow? _settings;

    public Tray(Controller controller)
    {
        _controller = controller;
        Forms.Application.SetColorMode(Forms.SystemColorMode.System);
        _flyout = new Flyout(controller, ShowSettings);

        _menu.Opening += (_, e) =>
        {
            BuildMenu();
            e.Cancel = false; // WinForms tự hủy khi menu còn trống lúc sắp mở.
        };

        using var icon = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(icon, Forms.SystemInformation.SmallIconSize),
            Text = "DTool",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) _flyout.Toggle();
        };
    }

    public void ShowError(string message) => _icon.ShowBalloonTip(5000, "DTool", message, Forms.ToolTipIcon.Warning);

    public void ShowSettings()
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow(_controller);
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show();
        }
        if (_settings.WindowState == WindowState.Minimized) _settings.WindowState = WindowState.Normal;
        _settings.Activate();
    }

    void BuildMenu()
    {
        while (_menu.Items.Count > 0) _menu.Items[0].Dispose();

        try
        {
            var now = _controller.Read();
            foreach (var logic in _controller.Logics)
            {
                var state = LogicEngine.Inspect(logic, now);
                _menu.Items.Add(new Forms.ToolStripMenuItem(Escape(logic.Name), null, async (_, _) => await RunAsync(logic))
                {
                    Checked = state.Active,
                    Enabled = state.Problem is null,
                    ToolTipText = state.Text,
                });
            }
        }
        catch (Exception e)
        {
            _menu.Items.Add(new Forms.ToolStripMenuItem($"Không đọc được thiết bị: {Escape(e.Message)}") { Enabled = false });
        }
        if (_menu.Items.Count == 0) _menu.Items.Add(new Forms.ToolStripMenuItem("Chưa có logic nào") { Enabled = false });

        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(new Forms.ToolStripMenuItem("Cài đặt...", null, (_, _) => ShowSettings()));
        _menu.Items.Add(new Forms.ToolStripMenuItem("Thoát DTool", null, (_, _) => Application.Current.Shutdown()));
    }

    async Task RunAsync(Logic logic)
    {
        var result = await _controller.RunAsync(logic);
        if (!result.Ok) ShowError($"{logic.Name}: {result.Error}");
    }

    // Trong menu WinForms, một dấu & là ký hiệu phím tắt.
    static string Escape(string text) => text.Replace("&", "&&");

    public void Dispose()
    {
        _icon.Visible = false; // Không ẩn thì biểu tượng còn sót lại trên khay.
        _icon.Dispose();
        _menu.Dispose();
    }
}
