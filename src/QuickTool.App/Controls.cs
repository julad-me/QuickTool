using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace QuickTool;

/// <summary>Nút bật/tắt chỉ gửi lệnh khi bấm chứ không tự đổi màu, vì trạng thái thật do Windows quyết định.</summary>
public sealed class StateButton : ToggleButton
{
    public static readonly RoutedEvent PressedEvent =
        EventManager.RegisterRoutedEvent(nameof(Pressed), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(StateButton));

    public event RoutedEventHandler Pressed { add => AddHandler(PressedEvent, value); remove => RemoveHandler(PressedEvent, value); }

    // Chuột, bàn phím và trình đọc màn hình đều đi qua hàm này.
    protected override void OnToggle() => RaiseEvent(new RoutedEventArgs(PressedEvent, this));
}

/// <summary>Xếp các nút thành cột bằng nhau. Tự chọn số cột nhiều nhất mà chữ vẫn vừa.</summary>
public sealed class EvenPanel : Panel
{
    public static readonly DependencyProperty MaxColumnsProperty = DependencyProperty.Register(
        nameof(MaxColumns), typeof(int), typeof(EvenPanel), new FrameworkPropertyMetadata(6, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }

    int _columns = 1;

    int Rows => (InternalChildren.Count + _columns - 1) / _columns;

    protected override Size MeasureOverride(Size available)
    {
        var children = InternalChildren.Cast<UIElement>().ToList();
        if (children.Count == 0) return default;
        foreach (var child in children) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var widest = children.Max(c => c.DesiredSize.Width);
        var width = double.IsInfinity(available.Width) ? widest * children.Count : available.Width;

        // Tối đa hai dòng chữ dài thì thu gọn bằng dấu ba chấm, còn hơn là mỗi nút chiếm một hàng.
        var fit = widest > 0 ? (int)(width / widest) : 1;
        _columns = Math.Clamp(Math.Max(fit, Math.Min(2, children.Count)), 1, Math.Min(children.Count, MaxColumns));
        foreach (var child in children) child.Measure(new Size(width / _columns, double.PositiveInfinity));
        return new Size(double.IsInfinity(available.Width) ? width : available.Width, children.Max(c => c.DesiredSize.Height) * Rows);
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (InternalChildren.Count == 0) return final;
        var (width, height) = (final.Width / _columns, final.Height / Rows);
        for (var i = 0; i < InternalChildren.Count; i++)
            InternalChildren[i].Arrange(new Rect(i % _columns * width, i / _columns * height, width, height));
        return final;
    }
}

/// <summary>Đối tượng hiển thị theo loại cài đặt.</summary>
public interface IHasKind
{
    SettingKind Kind { get; }
}

/// <summary>Chọn mẫu hiển thị theo loại cài đặt.</summary>
public sealed class KindTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Toggle { get; set; }
    public DataTemplate? Choice { get; set; }
    public DataTemplate? Range { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => (item as IHasKind)?.Kind switch
    {
        SettingKind.Choice => Choice,
        SettingKind.Range => Range,
        _ => Toggle,
    };
}
