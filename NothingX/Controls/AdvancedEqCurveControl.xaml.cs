using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using NothingX.ViewModels;

namespace NothingX.Controls;

/// <summary>
/// Interactive 8-band smooth frequency response curve visualizer matching Nothing X's Advanced EQ canvas.
/// Allows both observing slider changes and dragging nodes directly on the curve.
/// </summary>
public partial class AdvancedEqCurveControl : UserControl
{
    public static readonly DependencyProperty BandsProperty =
        DependencyProperty.Register(nameof(Bands), typeof(IEnumerable<EqBandViewModel>), typeof(AdvancedEqCurveControl),
            new PropertyMetadata(null, OnBandsChanged));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(AdvancedEqCurveControl),
            new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0xEC, 0x23, 0x2B)), OnVisualPropChanged));

    public IEnumerable<EqBandViewModel>? Bands
    {
        get => (IEnumerable<EqBandViewModel>?)GetValue(BandsProperty);
        set => SetValue(BandsProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    private readonly List<EqBandViewModel> _subscribed = [];

    public AdvancedEqCurveControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
        Unloaded += (_, _) => UnsubscribeAll();
    }

    private static void OnBandsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AdvancedEqCurveControl ctrl)
        {
            ctrl.HookBands(e.OldValue as IEnumerable<EqBandViewModel>, e.NewValue as IEnumerable<EqBandViewModel>);
            ctrl.Redraw();
        }
    }

    private static void OnVisualPropChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AdvancedEqCurveControl ctrl) ctrl.Redraw();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Redraw();

    private void HookBands(IEnumerable<EqBandViewModel>? oldBands, IEnumerable<EqBandViewModel>? newBands)
    {
        UnsubscribeAll();
        if (oldBands is INotifyCollectionChanged oldObs)
            oldObs.CollectionChanged -= OnCollectionChanged;

        if (newBands is INotifyCollectionChanged newObs)
            newObs.CollectionChanged += OnCollectionChanged;

        if (newBands != null)
        {
            foreach (var b in newBands)
            {
                b.PropertyChanged += OnBandPropertyChanged;
                _subscribed.Add(b);
            }
        }
    }

    private void UnsubscribeAll()
    {
        foreach (var b in _subscribed)
            b.PropertyChanged -= OnBandPropertyChanged;
        _subscribed.Clear();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        HookBands(null, Bands);
        Redraw();
    }

    private void OnBandPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EqBandViewModel.Gain))
            Redraw();
    }

    private void Redraw()
    {
        if (!IsLoaded) return;

        double w = GridCanvas.ActualWidth;
        double h = GridCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double padLeft = 34;
        double padRight = 14;
        double padTop = 12;
        double padBottom = 20;
        double plotW = w - padLeft - padRight;
        double plotH = h - padTop - padBottom;
        if (plotW <= 10 || plotH <= 10) return;

        // 1. Draw horizontal dB grid lines (+6, +3, 0, -3, -6)
        GridCanvas.Children.Clear();
        int[] dbLines = [6, 3, 0, -3, -6];
        foreach (int db in dbLines)
        {
            double y = padTop + (6.0 - db) / 12.0 * plotH;
            bool isZero = db == 0;
            var line = new Line
            {
                X1 = padLeft,
                Y1 = y,
                X2 = w - padRight,
                Y2 = y,
                Stroke = new SolidColorBrush(Color.FromArgb(isZero ? (byte)70 : (byte)28, 255, 255, 255)),
                StrokeThickness = 1,
                StrokeDashArray = isZero ? new DoubleCollection { 4, 4 } : new DoubleCollection { 1.5, 4.5 }
            };
            GridCanvas.Children.Add(line);

            if (db is 6 or 0 or -6)
            {
                var lbl = new TextBlock
                {
                    Text = db > 0 ? $"+{db}" : db.ToString(),
                    Foreground = new SolidColorBrush(Color.FromRgb(0x77, 0x77, 0x77)),
                    FontSize = 10,
                    FontFamily = TryFindResource("FontMono") as FontFamily ?? new FontFamily("Consolas")
                };
                Canvas.SetLeft(lbl, 2);
                Canvas.SetTop(lbl, y - 7);
                GridCanvas.Children.Add(lbl);
            }
        }

        var list = Bands?.ToList();
        if (list == null || list.Count < 2)
        {
            CurveStroke.Data = null;
            CurveFill.Data = null;
            NodesCanvas.Children.Clear();
            return;
        }

        // 2. Compute band points
        var pts = new Point[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            double x = padLeft + (double)i / (list.Count - 1) * plotW;
            double clamped = Math.Clamp(list[i].Gain, -6.0, 6.0);
            double y = padTop + (6.0 - clamped) / 12.0 * plotH;
            pts[i] = new Point(x, y);

            // Subtle vertical guide & Hz footer label
            var vLine = new Line
            {
                X1 = x,
                Y1 = padTop,
                X2 = x,
                Y2 = padTop + plotH,
                Stroke = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                StrokeThickness = 1
            };
            GridCanvas.Children.Add(vLine);

            var fLbl = new TextBlock
            {
                Text = list[i].Label,
                Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)),
                FontSize = 9.5,
                FontFamily = TryFindResource("FontMono") as FontFamily ?? new FontFamily("Consolas")
            };
            Canvas.SetLeft(fLbl, x - 12);
            Canvas.SetTop(fLbl, padTop + plotH + 4);
            GridCanvas.Children.Add(fLbl);
        }

        // 3. Smooth Catmull-Rom spline converted to cubic Beziers
        var strokeFig = new PathFigure { StartPoint = pts[0], IsClosed = false };
        var fillFig = new PathFigure { StartPoint = new Point(pts[0].X, padTop + plotH), IsClosed = true };
        fillFig.Segments.Add(new LineSegment(pts[0], false));

        for (int i = 0; i < pts.Length - 1; i++)
        {
            Point p0 = i > 0 ? pts[i - 1] : pts[i];
            Point p1 = pts[i];
            Point p2 = pts[i + 1];
            Point p3 = i + 2 < pts.Length ? pts[i + 2] : pts[i + 1];

            Point cp1 = new(
                p1.X + (p2.X - p0.X) / 6.0,
                Math.Clamp(p1.Y + (p2.Y - p0.Y) / 6.0, padTop, padTop + plotH));
            Point cp2 = new(
                p2.X - (p3.X - p1.X) / 6.0,
                Math.Clamp(p2.Y - (p3.Y - p1.Y) / 6.0, padTop, padTop + plotH));

            strokeFig.Segments.Add(new BezierSegment(cp1, cp2, p2, true));
            fillFig.Segments.Add(new BezierSegment(cp1, cp2, p2, false));
        }
        fillFig.Segments.Add(new LineSegment(new Point(pts[^1].X, padTop + plotH), false));

        CurveStroke.Stroke = AccentBrush;
        CurveStroke.Data = new PathGeometry([strokeFig]);

        Color c = AccentBrush is SolidColorBrush scb ? scb.Color : Color.FromRgb(0xEC, 0x23, 0x2B);
        CurveFill.Fill = new LinearGradientBrush(
            Color.FromArgb(65, c.R, c.G, c.B),
            Color.FromArgb(0, c.R, c.G, c.B),
            new Point(0.5, 0), new Point(0.5, 1));
        CurveFill.Data = new PathGeometry([fillFig]);

        // 4. Interactive draggable dots on the curve
        NodesCanvas.Children.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            int idx = i;
            var band = list[idx];
            var thumb = new Thumb
            {
                Width = 14,
                Height = 14,
                Cursor = System.Windows.Input.Cursors.SizeNS,
                ToolTip = $"{band.Label} Hz: {(band.Gain > 0 ? "+" : "")}{band.Gain:0.#} dB",
                Template = CreateNodeTemplate(AccentBrush)
            };
            Canvas.SetLeft(thumb, pts[idx].X - 7);
            Canvas.SetTop(thumb, pts[idx].Y - 7);

            thumb.DragDelta += (_, args) =>
            {
                double currentY = padTop + (6.0 - band.Gain) / 12.0 * plotH + args.VerticalChange;
                double clampedY = Math.Clamp(currentY, padTop, padTop + plotH);
                double rawDb = 6.0 - (clampedY - padTop) / plotH * 12.0;
                float snapped = (float)(Math.Round(rawDb * 2.0) / 2.0); // 0.5 dB steps
                if (Math.Abs(band.Gain - snapped) > 0.01f)
                {
                    band.Gain = Math.Clamp(snapped, -6f, 6f);
                }
            };

            NodesCanvas.Children.Add(thumb);
        }
    }

    private static ControlTemplate CreateNodeTemplate(Brush strokeBrush)
    {
        var factory = new FrameworkElementFactory(typeof(Ellipse));
        factory.SetValue(Shape.FillProperty, Brushes.White);
        factory.SetValue(Shape.StrokeProperty, strokeBrush);
        factory.SetValue(Shape.StrokeThicknessProperty, 2.5);
        factory.SetValue(WidthProperty, 12.0);
        factory.SetValue(HeightProperty, 12.0);
        return new ControlTemplate(typeof(Thumb)) { VisualTree = factory };
    }
}
