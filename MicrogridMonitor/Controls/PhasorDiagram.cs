using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MicrogridMonitor.Interop;
using MicrogridMonitor.Models;

namespace MicrogridMonitor.Controls
{
    public class PhasorDiagram : Control
    {
        public static readonly DependencyProperty PhasorsProperty =
            DependencyProperty.Register(
                nameof(Phasors),
                typeof(IEnumerable<ChannelPhasor>),
                typeof(PhasorDiagram),
                new PropertyMetadata(null, OnPhasorsChanged));

        public IEnumerable<ChannelPhasor>? Phasors
        {
            get => (IEnumerable<ChannelPhasor>?)GetValue(PhasorsProperty);
            set => SetValue(PhasorsProperty, value);
        }

        public static readonly DependencyProperty ScaleProperty =
            DependencyProperty.Register(
                nameof(Scale),
                typeof(double),
                typeof(PhasorDiagram),
                new PropertyMetadata(1.0, OnVisualPropertyChanged));

        public double Scale
        {
            get => (double)GetValue(ScaleProperty);
            set => SetValue(ScaleProperty, value);
        }

        public static readonly DependencyProperty ShowLabelsProperty =
            DependencyProperty.Register(
                nameof(ShowLabels),
                typeof(bool),
                typeof(PhasorDiagram),
                new PropertyMetadata(true, OnVisualPropertyChanged));

        public bool ShowLabels
        {
            get => (bool)GetValue(ShowLabelsProperty);
            set => SetValue(ShowLabelsProperty, value);
        }

        private static void OnPhasorsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((PhasorDiagram)d).InvalidateVisual();
        }

        private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((PhasorDiagram)d).InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            try
            {
                base.OnRender(drawingContext);

                double width = ActualWidth;
                double height = ActualHeight;

                if (!DataValidator.IsValidValue(width) || !DataValidator.IsValidValue(height) ||
                    width < 10 || height < 10)
                {
                    return;
                }

                double centerX = width / 2;
                double centerY = height / 2;
                double radius = Math.Min(width, height) * 0.4;

                DrawGrid(drawingContext, centerX, centerY, radius);
                DrawReferenceCircle(drawingContext, centerX, centerY, radius);

                if (Phasors != null)
                {
                    foreach (var phasor in Phasors)
                    {
                        try
                        {
                            DrawPhasor(drawingContext, phasor, centerX, centerY, radius);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Error drawing phasor: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"OnRender error: {ex.Message}");
            }
        }

        private void DrawGrid(DrawingContext dc, double cx, double cy, double r)
        {
            try
            {
                Pen gridPen = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 1);
                gridPen.Freeze();

                for (int i = 1; i <= 4; i++)
                {
                    double circleR = r * i / 4;
                    if (DataValidator.IsValidValue(circleR) && circleR > 0)
                    {
                        dc.DrawEllipse(null, gridPen, new Point(cx, cy), circleR, circleR);
                    }
                }

                DrawSafeLine(dc, gridPen, cx - r, cy, cx + r, cy);
                DrawSafeLine(dc, gridPen, cx, cy - r, cx, cy + r);
                DrawSafeLine(dc, gridPen,
                    cx - r * Math.Cos(Math.PI / 4), cy - r * Math.Sin(Math.PI / 4),
                    cx + r * Math.Cos(Math.PI / 4), cy + r * Math.Sin(Math.PI / 4));
                DrawSafeLine(dc, gridPen,
                    cx - r * Math.Cos(Math.PI / 4), cy + r * Math.Sin(Math.PI / 4),
                    cx + r * Math.Cos(Math.PI / 4), cy - r * Math.Sin(Math.PI / 4));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DrawGrid error: {ex.Message}");
            }
        }

        private void DrawSafeLine(DrawingContext dc, Pen pen, double x1, double y1, double x2, double y2)
        {
            if (DataValidator.IsValidValue(x1) && DataValidator.IsValidValue(y1) &&
                DataValidator.IsValidValue(x2) && DataValidator.IsValidValue(y2))
            {
                dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
            }
        }

        private void DrawReferenceCircle(DrawingContext dc, double cx, double cy, double r)
        {
            try
            {
                Pen axisPen = new Pen(new SolidColorBrush(Color.FromArgb(100, 100, 200, 255)), 2);
                axisPen.Freeze();
                dc.DrawEllipse(null, axisPen, new Point(cx, cy), r, r);

                Typeface typeface = new Typeface("Segoe UI");
                FormattedText text = new FormattedText(
                    "0°",
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    12,
                    Brushes.LightGray,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);

                double textX = cx + r - 20;
                double textY = cy - text.Height / 2;

                if (DataValidator.IsValidValue(textX) && DataValidator.IsValidValue(textY))
                {
                    dc.DrawText(text, new Point(textX, textY));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DrawReferenceCircle error: {ex.Message}");
            }
        }

        private void DrawPhasor(DrawingContext dc, ChannelPhasor phasor, double cx, double cy, double r)
        {
            try
            {
                double amplitude = DataValidator.ClampValue(phasor.Amplitude, 0.1, 1000.0, 220.0);
                double phase = DataValidator.SafePhase(phasor.Phase, 0.0);

                if (!DataValidator.IsValidValue(amplitude) || !DataValidator.IsValidValue(phase))
                {
                    return;
                }

                double maxAmplitude = 400.0;
                double length = Math.Min(amplitude / maxAmplitude * r, r);
                double angle = -phase;

                if (!DataValidator.IsValidValue(length) || !DataValidator.IsValidValue(angle))
                {
                    return;
                }

                double endX = cx + length * Math.Cos(angle);
                double endY = cy + length * Math.Sin(angle);

                if (!DataValidator.IsValidValue(endX) || !DataValidator.IsValidValue(endY))
                {
                    return;
                }

                Pen phasorPen = new Pen(phasor.Color, 3);
                phasorPen.Freeze();

                dc.DrawLine(phasorPen, new Point(cx, cy), new Point(endX, endY));

                DrawArrowHead(dc, cx, cy, endX, endY, phasor.Color);

                if (ShowLabels && length > 20)
                {
                    DrawPhasorLabel(dc, phasor, endX, endY, angle, amplitude, phase);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DrawPhasor error: {ex.Message}");
            }
        }

        private void DrawArrowHead(DrawingContext dc, double sx, double sy, double ex, double ey, Brush color)
        {
            try
            {
                if (!DataValidator.IsValidValue(sx) || !DataValidator.IsValidValue(sy) ||
                    !DataValidator.IsValidValue(ex) || !DataValidator.IsValidValue(ey))
                {
                    return;
                }

                double angle = Math.Atan2(ey - sy, ex - sx);
                double arrowSize = 12;

                double p1x = ex - arrowSize * Math.Cos(angle - Math.PI / 6);
                double p1y = ey - arrowSize * Math.Sin(angle - Math.PI / 6);
                double p2x = ex - arrowSize * Math.Cos(angle + Math.PI / 6);
                double p2y = ey - arrowSize * Math.Sin(angle + Math.PI / 6);

                if (!DataValidator.IsValidValue(p1x) || !DataValidator.IsValidValue(p1y) ||
                    !DataValidator.IsValidValue(p2x) || !DataValidator.IsValidValue(p2y))
                {
                    return;
                }

                StreamGeometry geometry = new StreamGeometry();
                using (StreamGeometryContext ctx = geometry.Open())
                {
                    ctx.BeginFigure(new Point(ex, ey), true, true);
                    ctx.LineTo(new Point(p1x, p1y), true, false);
                    ctx.LineTo(new Point(p2x, p2y), true, false);
                }
                geometry.Freeze();

                dc.DrawGeometry(color, null, geometry);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DrawArrowHead error: {ex.Message}");
            }
        }

        private void DrawPhasorLabel(DrawingContext dc, ChannelPhasor phasor, double endX, double endY, double angle,
            double amplitude, double phase)
        {
            try
            {
                Typeface typeface = new Typeface("Segoe UI");
                double fontSize = 12;
                Brush textBrush = phasor.Color;

                double phaseDegrees = phase * 180.0 / Math.PI;
                string label = $"{phasor.Name}: {amplitude:F1}V, {phaseDegrees:F1}°";

                FormattedText text = new FormattedText(
                    label,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    fontSize,
                    textBrush,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);

                double textX = endX + 10 * Math.Cos(angle);
                double textY = endY + 10 * Math.Sin(angle) - text.Height / 2;

                if (textX + text.Width > ActualWidth)
                    textX = endX - text.Width - 10 * Math.Cos(angle);
                if (textY < 0) textY = 5;
                if (textY + text.Height > ActualHeight)
                    textY = ActualHeight - text.Height - 5;

                if (DataValidator.IsValidValue(textX) && DataValidator.IsValidValue(textY))
                {
                    dc.DrawText(text, new Point(textX, textY));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DrawPhasorLabel error: {ex.Message}");
            }
        }
    }
}
