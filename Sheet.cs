using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Studio;

public static class Feedback
{
    public static readonly DependencyProperty CurveProperty = DependencyProperty.RegisterAttached(
        "Curve", typeof(CornerRadius), typeof(Feedback), new PropertyMetadata(new CornerRadius(16)));
    public static CornerRadius GetCurve(DependencyObject d) => (CornerRadius)d.GetValue(CurveProperty);
    public static void SetCurve(DependencyObject d, CornerRadius value) => d.SetValue(CurveProperty, value);

    public static readonly DependencyProperty KeyboardProperty = DependencyProperty.RegisterAttached(
        "Keyboard", typeof(bool), typeof(Feedback), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetKeyboard(DependencyObject d) => (bool)d.GetValue(KeyboardProperty);
    public static void SetKeyboard(DependencyObject d, bool value) => d.SetValue(KeyboardProperty, value);
}

partial class Shell
{
    readonly Grid layers = new();
    Sheet? activeSheet;

    // Sheets share the owner's theme, focus scope and DPI. No extra native caption or taskbar entry.
    sealed class Sheet
    {
        readonly Shell shell;
        readonly DispatcherFrame frame = new();
        readonly Grid shade;
        readonly Ceramic panel;
        readonly Button dismiss;
        IInputElement? previousFocus;
        Sheet? previous;
        bool? result;
        bool open;
        public bool? DialogResult { get => result; set { result = value; Close(); } }
        public event EventHandler? Loaded;
        public Button? DefaultButton;

        public Sheet(Shell owner, string title, UIElement body, double width, double height, FrameworkElement? accessory, Point? anchor = null)
        {
            shell = owner;
            shade = new Grid { Background = anchor.HasValue ? new SolidColorBrush(Color.FromArgb(32, 10, 14, 21)) : B("scrim") };
            WindowChrome.SetIsHitTestVisibleInChrome(shade, true);
            KeyboardNavigation.SetTabNavigation(shade, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetControlTabNavigation(shade, KeyboardNavigationMode.Cycle);
            dismiss = owner.Btn("", "close", Close, 2, "关闭");
            dismiss.Width = dismiss.Height = 38;
            Feedback.SetCurve(dismiss, new CornerRadius(19));
            var tools = accessory == null ? H(dismiss) : Actions(accessory, dismiss);
            var header = Dock(Txt(title, anchor.HasValue ? 14 : 21, White, true), right: tools);
            panel = new Ceramic
            {
                Mode = "Sheet",
                CornerRadius = new(30),
                Padding = anchor.HasValue ? new Thickness(15, 10, 15, 14) : new Thickness(27, 22, 27, 28),
                Width = width,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = Dock(body, Gap(header, 0, 0, 0, anchor.HasValue ? 5 : 16))
            };
            if (height > 0) panel.Height = height;
            shade.SizeChanged += (_, e) =>
            {
                panel.MaxHeight = Math.Max(0, e.NewSize.Height - 64);
                panel.MaxWidth = Math.Max(0, e.NewSize.Width - 64);
            };
            System.Windows.Automation.AutomationProperties.SetName(panel, title);
            if (anchor is Point at)
            {
                panel.HorizontalAlignment = HorizontalAlignment.Left;
                panel.VerticalAlignment = VerticalAlignment.Top;
                panel.CornerRadius = new(20);
                void Position()
                {
                    double x = Math.Clamp(at.X - 6, 14, Math.Max(14, shade.ActualWidth - panel.ActualWidth - 14));
                    double y = Math.Clamp(at.Y - 10, 14, Math.Max(14, shade.ActualHeight - panel.ActualHeight - 14));
                    panel.Margin = new(x, y, 0, 0);
                }
                shade.SizeChanged += (_, _) => Position();
                panel.SizeChanged += (_, _) => Position();
            }
            shade.Children.Add(panel);
            shade.MouseLeftButtonDown += (_, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, shade)) { e.Handled = true; Close(); }
            };
            if (anchor.HasValue)
            {
                shade.PreviewMouseRightButtonDown += (_, e) => { e.Handled = true; Close(); };
                KeyboardNavigation.SetDirectionalNavigation(shade, KeyboardNavigationMode.Cycle);
            }
            shade.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (e.Key == Key.Enter && e.OriginalSource is TextBox { AcceptsReturn: false } && DefaultButton != null)
                {
                    e.Handled = true;
                    DefaultButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
        }

        public bool? ShowDialog()
        {
            previous = shell.activeSheet;
            previousFocus = Keyboard.FocusedElement;
            shell.activeSheet = this;
            var under = shell.layers.Children[^1];
            under.IsHitTestVisible = false;
            shell.layers.Children.Add(shade);
            open = true;
            try
            {
                if (Motion.Enabled)
                {
                    var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    shade.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                    var shift = new TranslateTransform();
                    panel.RenderTransform = shift;
                    shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
                }
                shade.UpdateLayout();
                dismiss.Focus();
                Loaded?.Invoke(this, EventArgs.Empty);
                if (open) Dispatcher.PushFrame(frame);
                return result;
            }
            finally
            {
                Close();
                under.IsHitTestVisible = true;
                if (previousFocus is UIElement { IsVisible: true, IsEnabled: true } old && shell.activeSheet == previous)
                    old.Focus();
            }
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            shell.layers.Children.Remove(shade);
            shell.activeSheet = previous;
            frame.Continue = false;
        }
    }
    Sheet Modal(string title, UIElement body, double w = 540, double height = 0, FrameworkElement? action = null)
        => new(this, title, body, w, height, action);
}
