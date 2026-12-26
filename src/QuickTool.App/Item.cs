using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace QuickTool;

/// <summary>Đối tượng báo cho giao diện biết khi một thuộc tính thay đổi.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>Một lựa chọn đang hiện trên màn hình.</summary>
public sealed class OptionItem(Item owner, string value) : Observable
{
    public Item Owner { get; } = owner;
    public string Value { get; } = value;
    public string Label { get; set => Set(ref field, value); } = "";
    public string? Glyph { get; set => Set(ref field, value); }
    public string FullName { get; set => Set(ref field, value); } = "";
    public bool IsSelected { get; set => Set(ref field, value); }
}

/// <summary>Một cài đặt hoặc một logic đang hiện trên màn hình. Được cập nhật tại chỗ, để nút không bị vẽ lại khi trạng thái đổi.</summary>
public sealed class Item(string id) : Observable, IHasKind
{
    double _number;
    long _editedAt = long.MinValue / 2;

    public string Id { get; } = id;
    public bool IsLogic => Id.StartsWith(Logic.IdPrefix, StringComparison.Ordinal);
    public SettingKind Kind { get; set => Set(ref field, value); }
    public string Name { get; set => Set(ref field, value); } = "";
    public string Glyph { get; set => Set(ref field, value); } = "";

    /// <summary>Trạng thái bằng chữ, hoặc lý do không dùng được.</summary>
    public string Text { get; set => Set(ref field, value); } = "";
    public string ToolTip { get; set => Set(ref field, value); } = "";
    public bool IsOn { get; set => Set(ref field, value); }
    public bool CanRun { get; set => Set(ref field, value); } = true;
    public bool IsBusy { get; set => Set(ref field, value); }

    /// <summary>Có hiện tên không. Thanh kéo thường chỉ cần biểu tượng là đủ hiểu.</summary>
    public bool ShowName { get; set => Set(ref field, value); } = true;
    public double Min { get; set => Set(ref field, value); }
    public double Max { get; set => Set(ref field, value); } = 100;

    /// <summary>Nút bật/tắt đi kèm thanh kéo.</summary>
    public Item? Switch { get; set => Set(ref field, value); }
    public ObservableCollection<OptionItem> Options { get; } = [];

    /// <summary>Người dùng vừa kéo sang số mới.</summary>
    public event Action<Item, int>? Edited;

    /// <summary>Vị trí thanh kéo. Chỉ giao diện ghi vào đây, còn dữ liệu từ Windows đi qua <see cref="Update(Setting, bool)"/>.</summary>
    public double Number
    {
        get => _number;
        set
        {
            value = Math.Clamp(Math.Round(value), Min, Max);
            if (value == _number) return;
            _editedAt = Environment.TickCount64;
            Set(ref _number, value);
            Edited?.Invoke(this, (int)value);
        }
    }

    public void Update(Setting setting, bool busy)
    {
        Kind = setting.Kind;
        Name = setting.Name;
        Glyph = setting.CurrentGlyph;
        Text = setting.Problem ?? setting.Text;
        ToolTip = Text.Length > 0 ? $"{setting.Name}: {Text}" : setting.Name;
        IsOn = setting.IsOn;
        CanRun = setting.Problem is null;
        IsBusy = busy;
        Min = setting.Min;
        Max = setting.Max;
        // Đang kéo thì không để số cũ từ Windows giật thanh kéo lại.
        if (Setting.TryNumber(setting.Value, out var number) && Environment.TickCount64 - _editedAt > 1500) Set(ref _number, number, nameof(Number));

        Options.Sync(setting.Options, o => o.Value, i => i.Value, o => new OptionItem(this, o.Value), (item, option) =>
        {
            item.Label = option.Label;
            item.Glyph = option.Glyph;
            item.FullName = option.FullName;
            item.IsSelected = option.Value == setting.Value;
        });
    }

    public void Update(Logic logic, LogicState state, bool busy)
    {
        Name = logic.Name;
        Glyph = logic.Glyph;
        Text = state.Problem ?? (state.Active ? "Đang dùng, bấm để trả lại như trước" : logic.Description);
        ToolTip = state.Problem is { } problem ? $"{problem}\n{logic.Description}" : state.Active ? $"{Text}\n{logic.Description}" : logic.Description;
        IsOn = state.Active;
        CanRun = state.Problem is null;
        IsBusy = busy;
    }
}

static class CollectionSync
{
    /// <summary>Làm cho danh sách trên màn hình khớp với dữ liệu mới mà vẫn giữ lại các phần tử cũ.</summary>
    public static void Sync<TItem, TData>(this ObservableCollection<TItem> items, IReadOnlyList<TData> data,
        Func<TData, string> dataKey, Func<TItem, string> itemKey, Func<TData, TItem> create, Action<TItem, TData> update)
    {
        for (var i = 0; i < data.Count; i++)
        {
            var key = dataKey(data[i]);
            var found = i;
            while (found < items.Count && itemKey(items[found]) != key) found++;
            if (found == items.Count) items.Insert(i, create(data[i]));
            else if (found != i) items.Move(found, i);
            update(items[i], data[i]);
        }
        while (items.Count > data.Count) items.RemoveAt(items.Count - 1);
    }
}
