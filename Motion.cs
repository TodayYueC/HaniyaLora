using System.Windows.Media.Animation;

namespace Studio;

static class Motion
{
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    static DoubleAnimation To(double value, int duration, double? from = null)
        => new()
        {
            From = from,
            To = value,
            Duration = TimeSpan.FromMilliseconds(duration),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

    public static void Enter(UIElement view, double dy = 12)
    {
        if (!Enabled) return;
        var t = new TranslateTransform();
        view.RenderTransform = t;
        view.BeginAnimation(UIElement.OpacityProperty, To(1, 205, .20));
        t.BeginAnimation(TranslateTransform.YProperty, To(0, 295, dy));
    }
    public static void Highlight(ListBoxItem item)
    {
        if (!Enabled) return;
        var t = new TranslateTransform();
        item.RenderTransform = t;
        t.BeginAnimation(TranslateTransform.XProperty, To(0, 190, -4));
        item.BeginAnimation(UIElement.OpacityProperty, To(1, 150, .72));
    }
    public static void Pop(UIElement view)
    {
        if (!Enabled) return;
        var t = new ScaleTransform();
        view.RenderTransformOrigin = new(.5, .5);
        view.RenderTransform = t;
        var pulse = To(1, 270, .82);
        pulse.EasingFunction = new BackEase { Amplitude = .52, EasingMode = EasingMode.EaseOut };
        t.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
        t.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
    }
    public static void Button(Button button)
    {
        var scale = new ScaleTransform(); var move = new TranslateTransform();
        var group = new TransformGroup(); group.Children.Add(scale); group.Children.Add(move);
        button.RenderTransformOrigin = new(.5, .5); button.RenderTransform = group;
        void Animate(double size, double y, int duration)
        {
            if (!Enabled) return;
            var ease = To(size, duration);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, ease);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, ease);
            move.BeginAnimation(TranslateTransform.YProperty, To(y, duration));
        }
        button.MouseEnter += (_, _) => Animate(1.015, -1.4, 180);
        button.PreviewMouseLeftButtonDown += (_, _) => Animate(.948, 1.0, 90);
        button.PreviewMouseLeftButtonUp += (_, _) => Animate(1.015, -1.4, 205);
        button.LostMouseCapture += (_, _) => Animate(button.IsMouseOver ? 1.015 : 1, button.IsMouseOver ? -1.4 : 0, 195);
        button.MouseLeave += (_, _) => Animate(1, 0, 190);
    }
    public static void Tint(SolidColorBrush brush, Color target)
    {
        var start = brush.Color;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = target;
        if (!Enabled || start == target) return;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(start, target, TimeSpan.FromMilliseconds(230))
        { FillBehavior = FillBehavior.Stop, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
