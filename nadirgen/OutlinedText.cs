using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace nadirgen;

public sealed class OutlinedText : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = Register(nameof(Text), string.Empty);
    public static readonly DependencyProperty FontSizeProperty = Register(nameof(FontSize), 13.0);
    public static readonly DependencyProperty StrokeThicknessProperty = Register(nameof(StrokeThickness), 4.0);

    public static readonly DependencyProperty AccentLengthProperty = Register(nameof(AccentLength), 0);

    private FormattedText? _formatted;

    public string Text {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    // that many first characters are yellow
    public int AccentLength {
        get => (int)GetValue(AccentLengthProperty);
        set => SetValue(AccentLengthProperty, value);
    }

    public double FontSize {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public double StrokeThickness {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    private static DependencyProperty Register(string name, object defaultValue) =>
        DependencyProperty.Register(
            name,
            defaultValue.GetType(),
            typeof(OutlinedText),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    protected override Size MeasureOverride(Size availableSize)
    {
        var margin = StrokeThickness;
        var width = double.IsInfinity(availableSize.Width) ? 1000.0 : Math.Max(1.0, availableSize.Width - margin * 2);
        _formatted = new FormattedText(
            Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.SemiCondensed),
            FontSize,
            Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip) {
            MaxTextWidth = width,
            TextAlignment = TextAlignment.Center
        };
        var used = double.IsInfinity(availableSize.Width) ? _formatted.Width : width;
        return new Size(used + margin * 2, _formatted.Height + margin * 2);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_formatted is null) {
            return;
        }

        var margin = StrokeThickness;
        var geometry = _formatted.BuildGeometry(new Point(margin, margin));
        var pen = new Pen(Brushes.Black, StrokeThickness) { LineJoin = PenLineJoin.Round };
        drawingContext.DrawGeometry(null, pen, geometry);
        drawingContext.DrawGeometry(Brushes.White, null, geometry);
        if (AccentLength > 0 && _formatted.BuildHighlightGeometry(new Point(margin, margin), 0, AccentLength) is { } accent) {
            drawingContext.PushClip(accent);
            drawingContext.DrawGeometry(Brushes.Yellow, null, geometry);
            drawingContext.Pop();
        }
    }
}
