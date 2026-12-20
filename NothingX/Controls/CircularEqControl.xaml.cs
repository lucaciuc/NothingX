using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NothingX.Controls;

public enum EqBandType { Mid, Bass, Treble }

/// <summary>
/// 1:1 Android Nothing X 3.10.7 EqualizerActivity 3-band circular dial:
/// matte #1C1C1C surface, dot-matrix radial ticks, smooth organic glowing grey/white Catmull-Rom blob,
/// pure black center dot, and pure white thumbs with live signed monospace labels.
/// </summary>
public partial class CircularEqControl : UserControl
{
    public static readonly DependencyProperty BassValueProperty =
        DependencyProperty.Register(nameof(BassValue), typeof(float), typeof(CircularEqControl),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static readonly DependencyProperty MidValueProperty =
        DependencyProperty.Register(nameof(MidValue), typeof(float), typeof(CircularEqControl),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static readonly DependencyProperty TrebleValueProperty =
        DependencyProperty.Register(nameof(TrebleValue), typeof(float), typeof(CircularEqControl),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(CircularEqControl),
            new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0xEC, 0x23, 0x2B)), OnAccentChanged));

    public float BassValue
    {
        get => (float)GetValue(BassValueProperty);
        set => SetValue(BassValueProperty, value);
    }

    public float MidValue
    {
        get => (float)GetValue(MidValueProperty);
        set => SetValue(MidValueProperty, value);
    }

    public float TrebleValue
    {
        get => (float)GetValue(TrebleValueProperty);
        set => SetValue(TrebleValueProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CircularEqControl control && !control._isDragging)
        {
            control.UpdateUI();
        }
    }

    private static void OnAccentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CircularEqControl control)
        {
            control.UpdateBlobBrushes();
        }
    }

    private bool _isDragging;

    private const double MidAngle = -Math.PI / 2;
    private const double BassAngle = 150 * Math.PI / 180;
    private const double TrebleAngle = 30 * Math.PI / 180;

    public CircularEqControl()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            UpdateBlobBrushes();
            DrawAxes();
            UpdateUI();
        };
    }

    private void UpdateBlobBrushes()
    {
        if (EqBlob == null || EqBlobGlow == null) return;

        // Authentic Android 3.10.7 soft monochrome luminous radial-rim blob
        var mainFill = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.65,
            RadiusY = 0.65
        };
        mainFill.GradientStops.Add(new GradientStop(Color.FromArgb(40, 210, 210, 210), 0.0));
        mainFill.GradientStops.Add(new GradientStop(Color.FromArgb(72, 225, 225, 225), 0.68));
        mainFill.GradientStops.Add(new GradientStop(Color.FromArgb(148, 255, 255, 255), 1.0));
        mainFill.Freeze();

        var glowFill = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.7,
            RadiusY = 0.7
        };
        glowFill.GradientStops.Add(new GradientStop(Color.FromArgb(18, 255, 255, 255), 0.0));
        glowFill.GradientStops.Add(new GradientStop(Color.FromArgb(80, 255, 255, 255), 1.0));
        glowFill.Freeze();

        EqBlob.Fill = mainFill;
        EqBlobGlow.Fill = glowFill;
    }

    private void UserControl_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        DrawAxes();
        UpdateUI();
    }

    private void DrawAxes()
    {
        AxesCanvas.Children.Clear();

        double cx = ActualWidth / 2;
        double cy = ActualHeight / 2;
        double maxRadius = Math.Min(cx, cy) - 34;
        if (maxRadius <= 12) return;

        // Subtle Nothing dot-matrix ticks along each axis (-6..+6 dB stops)
        double[] angles = [MidAngle, BassAngle, TrebleAngle];
        var dotBrush = new SolidColorBrush(Color.FromArgb(72, 255, 255, 255));
        dotBrush.Freeze();
        var zeroDotBrush = new SolidColorBrush(Color.FromArgb(128, 255, 255, 255));
        zeroDotBrush.Freeze();

        foreach (double angle in angles)
        {
            for (int step = -5; step <= 6; step++)
            {
                double r = GetRadiusForValue(maxRadius, step);
                double dotSize = step == 0 ? 3.5 : 2.2;
                var dot = new Ellipse
                {
                    Width = dotSize,
                    Height = dotSize,
                    Fill = step == 0 ? zeroDotBrush : dotBrush
                };
                Canvas.SetLeft(dot, cx + Math.Cos(angle) * r - dotSize / 2);
                Canvas.SetTop(dot, cy + Math.Sin(angle) * r - dotSize / 2);
                AxesCanvas.Children.Add(dot);
            }
        }
    }

    private static double GetRadiusForValue(double maxRadius, double value)
    {
        double clamped = Math.Clamp(value, -6.0, 6.0);
        double normalized = (clamped + 6.0) / 12.0;
        return maxRadius * (0.14 + normalized * 0.86);
    }

    private static float GetValueFromRadius(double maxRadius, double radius)
    {
        double normalized = (radius / maxRadius - 0.14) / 0.86;
        normalized = Math.Clamp(normalized, 0.0, 1.0);
        return (float)Math.Round(-6.0 + normalized * 12.0);
    }

    private static Point GetPointForValue(double cx, double cy, double maxRadius, double value, double angleRads)
    {
        double radius = GetRadiusForValue(maxRadius, value);
        return new Point(cx + Math.Cos(angleRads) * radius, cy + Math.Sin(angleRads) * radius);
    }

    private static string FormatGain(float value)
    {
        int v = (int)Math.Round(value);
        return v > 0 ? $"+{v}" : v.ToString();
    }

    /// <summary>
    /// Builds a smooth closed organic curve passing gently around all 3 EQ band thumbs
    /// (1:1 Android Nothing X EqualizerActivity organic lobe geometry).
    /// </summary>
    private static PathGeometry BuildOrganicBlob(Point cxPt, Point pMid, Point pTreble, Point pBass, double maxRadius)
    {
        // Compute 3 intermediate waist control points between adjacent band axes (at 120° mid-angles)
        // so the curve rounds naturally like the Android Equalizer lobe rather than a hard triangle.
        double rMid = Math.Sqrt(Math.Pow(pMid.X - cxPt.X, 2) + Math.Pow(pMid.Y - cxPt.Y, 2));
        double rTreble = Math.Sqrt(Math.Pow(pTreble.X - cxPt.X, 2) + Math.Pow(pTreble.Y - cxPt.Y, 2));
        double rBass = Math.Sqrt(Math.Pow(pBass.X - cxPt.X, 2) + Math.Pow(pBass.Y - cxPt.Y, 2));

        double w1 = Math.Max(maxRadius * 0.22, (rMid + rTreble) * 0.42);
        double w2 = Math.Max(maxRadius * 0.22, (rTreble + rBass) * 0.42);
        double w3 = Math.Max(maxRadius * 0.22, (rBass + rMid) * 0.42);

        double a1 = -30 * Math.PI / 180;
        double a2 = 90 * Math.PI / 180;
        double a3 = 210 * Math.PI / 180;

        Point[] pts =
        [
            pMid,
            new Point(cxPt.X + Math.Cos(a1) * w1, cxPt.Y + Math.Sin(a1) * w1),
            pTreble,
            new Point(cxPt.X + Math.Cos(a2) * w2, cxPt.Y + Math.Sin(a2) * w2),
            pBass,
            new Point(cxPt.X + Math.Cos(a3) * w3, cxPt.Y + Math.Sin(a3) * w3)
        ];

        // Closed Catmull-Rom -> Cubic Bezier conversion (tension = 0.24)
        var figure = new PathFigure { StartPoint = pts[0], IsClosed = true, IsFilled = true };
        int n = pts.Length;
        const double k = 0.24;

        for (int i = 0; i < n; i++)
        {
            Point p0 = pts[(i - 1 + n) % n];
            Point p1 = pts[i];
            Point p2 = pts[(i + 1) % n];
            Point p3 = pts[(i + 2) % n];

            Point cp1 = new(p1.X + (p2.X - p0.X) * k, p1.Y + (p2.Y - p0.Y) * k);
            Point cp2 = new(p2.X - (p3.X - p1.X) * k, p2.Y - (p3.Y - p1.Y) * k);
            figure.Segments.Add(new BezierSegment(cp1, cp2, p2, true));
        }

        var geom = new PathGeometry();
        geom.Figures.Add(figure);
        return geom;
    }

    private void UpdateUI()
    {
        double cx = ActualWidth / 2;
        double cy = ActualHeight / 2;
        double maxRadius = Math.Min(cx, cy) - 34;
        if (maxRadius <= 12) return;

        Point pMid = GetPointForValue(cx, cy, maxRadius, MidValue, MidAngle);
        Point pBass = GetPointForValue(cx, cy, maxRadius, BassValue, BassAngle);
        Point pTreble = GetPointForValue(cx, cy, maxRadius, TrebleValue, TrebleAngle);

        Canvas.SetLeft(MidThumb, pMid.X);
        Canvas.SetTop(MidThumb, pMid.Y);

        Canvas.SetLeft(BassThumb, pBass.X);
        Canvas.SetTop(BassThumb, pBass.Y);

        Canvas.SetLeft(TrebleThumb, pTreble.X);
        Canvas.SetTop(TrebleThumb, pTreble.Y);

        // Live perimeter labels matching Android 3.10.7 ("Mid -1", "Bass +4", "Treble +2")
        MidLabel.Text = $"Mid {FormatGain(MidValue)}";
        BassLabel.Text = $"Bass {FormatGain(BassValue)}";
        TrebleLabel.Text = $"Treble {FormatGain(TrebleValue)}";

        MidLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        BassLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        TrebleLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        Canvas.SetLeft(MidLabel, cx - MidLabel.DesiredSize.Width / 2);
        Canvas.SetTop(MidLabel, 8);

        Canvas.SetLeft(BassLabel, 14);
        Canvas.SetTop(BassLabel, ActualHeight - BassLabel.DesiredSize.Height - 10);

        Canvas.SetLeft(TrebleLabel, ActualWidth - TrebleLabel.DesiredSize.Width - 14);
        Canvas.SetTop(TrebleLabel, ActualHeight - TrebleLabel.DesiredSize.Height - 10);

        var blob = BuildOrganicBlob(new Point(cx, cy), pMid, pTreble, pBass, maxRadius);
        EqBlob.Data = blob;
        EqBlobGlow.Data = blob;
    }

    private void Thumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb) return;

        _isDragging = true;

        double cx = ActualWidth / 2;
        double cy = ActualHeight / 2;
        double maxRadius = Math.Min(cx, cy) - 34;

        double currentX = Canvas.GetLeft(thumb) + e.HorizontalChange;
        double currentY = Canvas.GetTop(thumb) + e.VerticalChange;

        if (Enum.TryParse<EqBandType>(thumb.Tag?.ToString(), out var bandType))
        {
            double angle = bandType switch
            {
                EqBandType.Mid => MidAngle,
                EqBandType.Bass => BassAngle,
                EqBandType.Treble => TrebleAngle,
                _ => MidAngle
            };

            double dx = currentX - cx;
            double dy = currentY - cy;
            double projected = dx * Math.Cos(angle) + dy * Math.Sin(angle);
            float val = GetValueFromRadius(maxRadius, Math.Max(0, projected));

            switch (bandType)
            {
                case EqBandType.Mid:
                    if (MidValue != val) MidValue = val;
                    break;
                case EqBandType.Bass:
                    if (BassValue != val) BassValue = val;
                    break;
                case EqBandType.Treble:
                    if (TrebleValue != val) TrebleValue = val;
                    break;
            }
        }

        UpdateUI();
        _isDragging = false;
    }
}
