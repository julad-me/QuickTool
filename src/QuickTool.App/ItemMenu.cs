using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace QuickTool;

/// <summary>Menu chuột phải của một cài đặt hoặc một logic.</summary>
static class ItemMenu
{
    /// <summary>Menu khi bấm chuột phải vào nút trong bảng.</summary>
    public static ContextMenu ForPanel(App app, string id)
    {
        var menu = new ContextMenu();
        var setting = app.Controller.Find(id);
        if (CanRunInOneClick(setting)) AddQuickAccess(menu, app, id);
        if (app.Controller.FindLogic(id) is { } logic)
        {
            menu.Items.Add(new Separator());
            Add(menu, "\uE70F", "Sửa logic...", () => app.EditLogic(logic));
            Add(menu, "\uE74D", "Xóa logic", () => app.TrySave(app.Controller.Config.Remove(id)));
        }
        if (setting is not null)
        {
            if (menu.Items.Count > 0) menu.Items.Add(new Separator());
            Add(menu, "\uED1A", "Ẩn khỏi bảng này", () => app.TrySave(app.Controller.Config.Show(id, false)));
            if (setting.Page is { } page) Add(menu, "\uE8A7", "Mở trong Cài đặt Windows", () => OpenPage(app, page));
        }
        return menu;
    }

    /// <summary>Menu khi bấm chuột phải vào biểu tượng riêng cạnh đồng hồ.</summary>
    public static ContextMenu ForPinned(App app, string id)
    {
        var menu = new ContextMenu();
        if (app.Controller.Find(id) is { Kind: SettingKind.Choice } choice)
        {
            AddOptions(menu, app, choice);
            menu.Items.Add(new Separator());
        }
        AddQuickAccess(menu, app, id);
        menu.Items.Add(new Separator());
        Add(menu, "\uE713", "Mở bảng QuickTool", app.Panel.ShowNow);
        return menu;
    }

    /// <summary>Thêm từng lựa chọn, lựa chọn đang dùng có dấu chọn.</summary>
    public static void AddOptions(ContextMenu menu, App app, Setting setting)
    {
        foreach (var option in setting.Options)
            Add(menu, option.Glyph ?? setting.Glyph, option.Label, () => app.SetAndReport(setting.Id, option.Value), option.Value == setting.Value);
    }

    public static MenuItem Add(ContextMenu menu, string glyph, string text, Action action, bool isChecked = false)
    {
        const string checkMark = "\uE73E";
        var item = new MenuItem
        {
            // Một dấu gạch dưới trong tiêu đề menu là ký hiệu phím tắt, nên phải viết đôi.
            Header = text.Replace("_", "__"),
            IsChecked = isChecked,
            // Theme Fluent của WPF không vẽ dấu chọn cho mục đang được chọn, nên tự vẽ.
            Icon = new Icon { Glyph = isChecked ? checkMark : glyph, Size = 14, Margin = new Thickness(0, 0, 6, 0) },
        };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    static bool CanRunInOneClick(Setting? setting) => setting is null || setting.Kind != SettingKind.Range;

    static void AddQuickAccess(ContextMenu menu, App app, string id)
    {
        var config = app.Controller.Config;
        var pinned = config.Pinned.Contains(id);
        Add(menu, pinned ? "\uE77A" : "\uE718", pinned ? "Bỏ nút cạnh đồng hồ" : "Thêm nút cạnh đồng hồ", () => app.TrySave(config.Pin(id, !pinned)));
        var hotkey = config.Hotkeys.GetValueOrDefault(id);
        Add(menu, "\uE765", hotkey is null ? "Đặt phím tắt..." : $"Phím tắt: {hotkey}...", () => app.AskHotkey(id));
        Add(menu, "\uE71B", "Tạo lối tắt ngoài desktop", () => app.CreateShortcut(id));
    }

    static void OpenPage(App app, string page)
    {
        try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) { app.Report(Outcome.Error("QuickTool", $"Không mở được Cài đặt Windows: {e.Message}")); }
    }
}
