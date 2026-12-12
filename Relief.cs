using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Studio;

// Native rendering of the Haniya Relief UI tokens, in device-independent pixels.
record Palette(string Name, string Base, string Shade, string Ink, string Secondary, string Accent, string End, bool Dark = false)
{
    public static Palette[] All = [
        new("铂雾","E6EAF1","A9B5C9","2F3648","6F7890","6A86F2","AA8CF0"),
        new("月岩","E9E7EF","B2ADC6","332F45","746E8C","8072E0","D291C8"),
        new("香槟","EFEBE5","C4B8A8","3B342D","7D7366","BA8B5C","E2A88C"),
        new("烟玫","EFE8EB","C6B3BC","3C2F37","80707A","C77391","E6A59A")
    ];
    static readonly Palette[] Nights = [
        new("铂雾","262A33","14171D","E8EBF3","A4ADC2","849CFF","BEA6FF",true),
        new("月岩","2B2836","17151F","F0ECFA","BAB0CE","AB96FF","E99EDB",true),
        new("香槟","302A25","171310","FBF0E3","C6B7A9","E8B479","F59F85",true),
        new("烟玫","32272E","191319","F9EBF2","C9ADBC","F38DB3","FFB9A4",true)
    ];
    public static Palette Pick(int index, bool dark) => (dark ? Nights : All)[Math.Clamp(index, 0, All.Length - 1)];
    public static Palette Current = All[0];
    public static Color C(string s) => (Color)ColorConverter.ConvertFromString("#" + s);
    public static Color Mix(Color a, Color b, double amount)
    {
        byte L(byte x, byte y) => (byte)Math.Round(x + (y - x) * amount);
        return Color.FromArgb(L(a.A, b.A), L(a.R, b.R), L(a.G, b.G), L(a.B, b.B));
    }
    public Color Bg => C(Base);
    public Color Shadow => C(Shade);
    public Color Hi => Dark ? Mix(Bg,C(Ink),.09) : Colors.White;
    public Color Mid => Mix(C(Accent), C(End), .35);
    public Color Role(string s) => s switch
    {
        "FFFFFF" => Colors.White,
        "onPrimary" => Dark ? C(Base) : Colors.White,
        "scrim" => Color.FromArgb(Dark ? (byte)134 : (byte)68, 15, 20, 32),
        "added" => Dark ? C("8DE2BF") : C("126449"),
        "removed" => Dark ? C("FFA3AD") : C("9B3046"),
        "addedBg" => Mix(Bg, C("3AB28D"), Dark ? .19 : .14),
        "removedBg" => Mix(Bg, C("E45A79"), Dark ? .18 : .12),
        "00000000" => Colors.Transparent,
        "EEF1FA" => C(Ink),
        "B8AEFF" or "65DBB9" => Dark ? Mix(Mid,C(Ink),.20) : Mix(Mid,C(Ink),.40),
        "press" => Mix(Bg,C(Accent),Dark ? .24 : .18),
        "focus" => Mix(C(Accent),C(Ink),.18),
        "10131D" or "191E2B" or "141824" or "131722" => Bg,
        "2A3142" => Mix(Bg, Shadow, .32),
        "hover" => Mix(Bg, C(Accent), .07),
        "selected" => Mix(Bg, C(Accent), .16),
        _ => Mix(C(Secondary), C(Ink), .16)
    };
    public LinearGradientBrush Glaze => new(C(Accent), C(End), new Point(0, 0), new Point(1, 1));
    public LinearGradientBrush ActionFill => Dark ? Glaze :
        new(Mix(C(Accent), C(Ink), .36), Mix(C(End), C(Ink), .45), new Point(0, 0), new Point(1, 1));
    static readonly Dictionary<string, SolidColorBrush> brushes = [];
    public static SolidColorBrush Brush(string name)
    {
        if (!brushes.TryGetValue(name, out var value)) brushes[name] = value = new(Current.Role(name)); return value;
    }
    public static void Apply(int n, bool night)
    {
        Current = Pick(n, night);
        foreach (var (name, b) in brushes.ToArray()) { if (b.IsFrozen) brushes[name] = new(Current.Role(name)); else b.Color = Current.Role(name); }
        foreach (var key in new[] { "EEF1FA", "A1ABC3", "B8AEFF", "hover", "selected", "2A3142", "focus", "press", "191E2B" })
            Application.Current.Resources[key] = Brush(key).Clone();
    }
    public static void Fade(UIElement e)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var k = new DoubleAnimationUsingKeyFrames();
        k.KeyFrames.Add(new DiscreteDoubleKeyFrame(.22, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        k.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), new KeySpline(.2, .8, .2, 1)));
        e.BeginAnimation(UIElement.OpacityProperty, k);
    }
}

public class Ceramic : Border
{
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(nameof(Mode), typeof(string), typeof(Ceramic), new FrameworkPropertyMetadata("Raised", FrameworkPropertyMetadataOptions.AffectsRender));
    public string Mode { get => (string)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }

    static Color A(Color c, double a) { c.A = (byte)Math.Clamp(Math.Round(a * 255), 0, 255); return c; }
    static readonly Dictionary<(Palette, string), List<(Brush b, double x, double y, double spread)>> cached = [];
    static List<(Brush, double, double, double)> Layers(Palette p, string mode)
    {
        if (cached.TryGetValue((p, mode), out var l)) return l;
        l = []; cached[(p, mode)] = l;
        bool primary = mode == "Primary", card = mode == "Raised";
        double radius = primary ? 13 : card ? 18 : 9;
        double offset = primary ? 4 : card ? 7 : 3.5;
        void Shadow(Color c, double opacity, double x, double y, double blur)
        {
            const int steps = 21;
            for (int i = steps; i >= 0; i--)
            {
                double a = (i / (double)steps - .5) * 2.75;
                double alpha = opacity * 1.16 * Math.Exp(-a * a * 2) * 2.75 / steps;
                var brush = new SolidColorBrush(A(c, alpha)); brush.Freeze();
                l.Add((brush, x, y, a * blur * .72));
            }
        }
        if (mode == "Sheet")
        {
            Shadow(Color.FromRgb(10, 13, 23), p.Dark ? .60 : .21, 0, 12, 27);
            Shadow(Color.FromRgb(10, 13, 23), .10, 0, 3, 8);
            return l;
        }
        var upper = p.Dark ? offset * .5 : offset;
        Shadow(p.Hi, p.Dark ? .55 : .95, -upper, -upper, p.Dark ? radius * 1.6 : radius);
        Shadow(primary ? p.Mid : p.Shadow, primary ? .27 : p.Dark ? .85 : .55, offset, primary ? 5 : offset, radius);
        return l;
    }
    protected override void OnRender(DrawingContext dc)
    {
        var p = Palette.Current;
        if (RenderSize.Width < 1 || RenderSize.Height < 1) return;
        var rect = new Rect(RenderSize);
        double r = Math.Min(CornerRadius.TopLeft, Math.Min(rect.Width, rect.Height) / 2);
        if (Mode == "Flat") { dc.DrawRoundedRectangle(Brushes.Transparent, null, rect, r, r); return; }
        if (Mode == "Inset" || Mode == "Selected")
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Palette.Mix(p.Bg, p.Shadow, p.Dark ? .22 : .05)), null, rect, r, r);
            for (int i = 0; i < 10; i++)
            {
                double q = i * .7 + .4; var box = rect; box.Inflate(-q, -q); if (box.IsEmpty) break;
                double f = Math.Pow(1 - i / 10d, 2);
                var sweep = new LinearGradientBrush(A(p.Shadow, f * (p.Dark ? .88 : .64)), A(p.Hi, f * (p.Dark ? .24 : 1)), new Point(0, 0), new Point(1, 1));
                dc.DrawRoundedRectangle(null, new(sweep, 1.12), box, Math.Max(r - q, 0), Math.Max(r - q, 0));
            }
            return;
        }
        bool glaze = Mode == "Primary";
        foreach (var (brush, x, y, d) in Layers(p, Mode))
        {
            var box = rect; box.Inflate(d, d); if (box.IsEmpty) continue; box.Offset(x, y);
            dc.DrawRoundedRectangle(brush, null, box, Math.Max(0, r + d), Math.Max(0, r + d));
        }
        var face = new LinearGradientBrush(Palette.Mix(p.Bg, p.Hi, .42), Palette.Mix(p.Bg, p.Shadow, .05), new Point(0, 0), new Point(1, 1));
        face.GradientStops.Add(new(p.Bg, .5));
        var edge = new LinearGradientBrush(A(Colors.White, glaze ? .55 : p.Dark ? .07 : .85), A(p.Dark ? Colors.Black : p.Shadow, p.Dark ? .25 : .16), new Point(0, 0), new Point(1, 1));
        edge.GradientStops.Add(new(Colors.Transparent, .5));
        dc.DrawRoundedRectangle(glaze ? p.ActionFill : face, new(edge, 1.2), rect, r, r);
    }
}
static partial class Art
{
    static readonly Dictionary<(string, bool), DrawingImage> cache = [];
    static Geometry Stroke(string key, string data, bool echo)
    {
        var rng = new Random(key.Aggregate(echo ? 42 : 123, (h, c) => unchecked(h * 31 + c)));
        var result = new StreamGeometry();
        using (var pen = result.Open())
        {
            foreach (var contour in Geometry.Parse(data).GetFlattenedPathGeometry(.045, ToleranceType.Absolute).Figures)
            {
                PathGeometry g = new([contour]);
                var positions = new List<Point> { contour.StartPoint };
                foreach (var segment in contour.Segments)
                {
                    if (segment is PolyLineSegment poly) positions.AddRange(poly.Points);
                    else if (segment is LineSegment line) positions.Add(line.Point);
                }
                if (contour.IsClosed) positions.Add(contour.StartPoint);
                double len = 0; for (int i = 1; i < positions.Count; i++) len += (positions[i] - positions[i - 1]).Length;
                if (len < .1) continue;
                bool closed = contour.IsClosed || (positions[^1] - positions[0]).Length < .5;
                double Rand(double a, double b) => a + (b - a) * rng.NextDouble();
                var w1 = Math.Tau / Rand(6.5, 9.5); var w2 = Math.Tau / Rand(2.6, 3.8);
                var p1 = Rand(0, Math.Tau); var p2 = Rand(0, Math.Tau);
                var start = echo ? .08 * len : closed ? 0 : -Rand(.2, .5);
                var end = echo ? .92 * len : len + (closed ? Math.Clamp(.12 * len, .8, 2.2) : Rand(.3, .9));
                int n = Math.Max(2, (int)Math.Ceiling((end - start) / .9)); Point last = default;
                for (int i = 0; i <= n; i++)
                {
                    double s = start + (end - start) * i / n;
                    double t = closed && s > len ? (s - len) / len : Math.Clamp(s / len, 0, 1);
                    g.GetPointAtFractionLength(t, out var point, out var tangent);
                    var v = new Vector(tangent.X, tangent.Y);
                    if (v.Length < .01) v = new Vector(1, 0); else v.Normalize();
                    double jitter = (echo ? .55 : .34) * Math.Min(len / 5, 1) * (.65 * Math.Sin(w1 * s + p1) + .35 * Math.Sin(w2 * s + p2));
                    if (!closed) point += v * (s - Math.Clamp(s, 0, len));
                    point += new Vector(-v.Y, v.X) * (jitter + (closed ? .28 * Math.Max(s - len, 0) : 0));
                    if (i == 0) pen.BeginFigure(point, false, false);
                    else pen.QuadraticBezierTo(last, i == n ? point : last + (point - last) * .5, true, true);
                    last = point;
                }
            }
        }
        result.Freeze(); return result;
    }
    public static Image Icon(string glyph, double size, string color)
    {
        var pal = Palette.Current; string key = Symbols.GetValueOrDefault(glyph, glyph);
        var k = (key + color + pal.Name, pal.Dark);
        if (!cache.TryGetValue(k, out var image))
        {
            DrawingGroup drawing = new();
            using (var dc = drawing.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(-.5, -.5, 25, 25));
                Brush tint = color == "B8AEFF" ? pal.Glaze : new SolidColorBrush(pal.Role(color));
                void Draw(bool echo)
                {
                    var ink = new Pen(tint, echo ? .8 : 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                    dc.PushOpacity(echo ? .34 : 1); dc.DrawGeometry(null, ink, Stroke(key, Paths.GetValueOrDefault(key, Paths["note"]), echo)); dc.Pop();
                }
                Draw(false); if (!pal.Dark) Draw(true);
            }
            image = new DrawingImage(drawing); image.Freeze(); cache[k] = image;
        }
        return new Image { Source = image, Tag = (glyph, size, color), Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
    }
    public static FrameworkElement Mark(bool word, double height)
    {
        var path = new System.Windows.Shapes.Path { Tag = word ? "word" : "Orbit", Data = Geometry.Parse(word ? Word : Orbit), Fill = word ? Palette.Brush("EEF1FA") : Palette.Current.Glaze, Stretch = Stretch.Uniform, Width = height * (word ? 2.93 : .883), Height = height, VerticalAlignment = VerticalAlignment.Center };
        return path;
    }
}
