using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace Studio;

partial class Shell
{
    void ToggleDark() => ApplyTheme(prefs.Theme, !prefs.Night);

    void ApplyTheme(int index, bool night)
    {
        if (busy || index == prefs.Theme && night == prefs.Night) return;
        prefs.Theme = index;
        prefs.Night = night;
        prefs.Save();
        Palette.Apply(index, night);
        int mode = night ? 1 : 0;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref mode, 4);

        // Update views in place, keeping drafts, focus and list selection intact.
        var theme = Palette.Current;
        string? focus = Keyboard.FocusedElement is Button focused
            ? System.Windows.Automation.AutomationProperties.GetName(focused) : null;
        void Paint(DependencyObject visual)
        {
            if (visual is ContentControl { Tag: "Appearance" } selector)
            {
                var restoreFocus = selector.IsKeyboardFocusWithin;
                selector.Content = ThemeChoices();
                Motion.Enter(selector,5);
                if (restoreFocus && focus != null)
                {
                    selector.UpdateLayout();
                    FindButton(selector, focus)?.Focus();
                }
                return;
            }
            if (visual is Ceramic surface) surface.InvalidateVisual();
            if (visual is Image { Tag: ValueTuple<string, double, string> info } image)
                image.Source = Art.Icon(info.Item1, info.Item2, info.Item3).Source;
            if (visual is System.Windows.Shapes.Path { Tag: "Orbit" } shape) shape.Fill = theme.Glaze;
            if (visual is Border { Tag: "Divider" } divider)
                divider.Background = new LinearGradientBrush(theme.Shadow, theme.Hi, 90);
            if (visual is Border { Tag: "ChartFill" } fill) fill.Background = theme.Glaze;
            if (visual is Button { ToolTip: "切换明暗模式" } btn)
                btn.Content = I(night ? "sun" : "moon", 21);
            for (int j = 0; j < VisualTreeHelper.GetChildrenCount(visual); j++)
                Paint(VisualTreeHelper.GetChild(visual, j));
        }
        Paint(layers);
    }

    static Button? FindButton(DependencyObject parent, string label)
    {
        if (parent is Button b && System.Windows.Automation.AutomationProperties.GetName(b) == label) return b;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var match = FindButton(VisualTreeHelper.GetChild(parent, i), label);
            if (match != null) return match;
        }
        return null;
    }

    ContentControl ThemeSelector() => new() { Tag = "Appearance", Content = ThemeChoices() };

    FrameworkElement ThemeChoices()
    {
        var modes = new UniformGrid { Rows = 1, Columns = 2, Width = 220 };
        foreach (bool dark in new[] { false, true })
        {
            var selected = prefs.Night == dark;
            var button = Btn(dark ? "深色" : "浅色", dark ? "moon" : "sun",
                () => ApplyTheme(prefs.Theme, dark), selected ? 0 : 2);
            button.Height = 36;
            button.Padding = new(10, 0, 10, 0);
            Feedback.SetCurve(button, new(14));
            modes.Children.Add(Gap(button, 3, 0, 3));
        }
        var segment = new Ceramic { Mode = "Inset", Padding = new(4, 6, 4, 6), CornerRadius = new(19), Child = modes };
        var selector = new UniformGrid { Rows = 1, Columns = Palette.All.Length };
        for (int i = 0; i < Palette.All.Length; i++)
        {
            int choice = i;
            var palette = Palette.Pick(choice, prefs.Night);
            bool active = choice == prefs.Theme;
            var button = Btn("", "", () => ApplyTheme(choice, prefs.Night), active ? 3 : 0, palette.Name);
            button.Width = double.NaN;
            button.Height = 88;
            Feedback.SetCurve(button, new(19));
            var swatch = new Border
            {
                CornerRadius = new(15), Width = 30, Height = 30, Background = palette.Glaze,
                Child = active ? I("check", 21, "FFFFFF") : null
            };
            var name = Txt(palette.Name, 13, active ? Lilac : White, active);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            button.Content = V(swatch, Gap(name, 0, 8));
            System.Windows.Automation.AutomationProperties.SetItemStatus(button, active ? "已选中" : "");
            selector.Children.Add(Gap(button, 7, 0, 7));
        }
        return V(Dock(Txt("显示模式", 14, White, true), right: segment),
            Gap(Rule(), 0, 20, 0, 15), Gap(Txt("主题色", 14, White, true), 0, 0, 0, 16),
            Gap(selector, -6, 0, -6, 4));
    }

    void Themes()
    {
        if (busy) return;
        var modal = Modal("外观主题", ThemeSelector(), 538);
        modal.ShowDialog();
    }
}
