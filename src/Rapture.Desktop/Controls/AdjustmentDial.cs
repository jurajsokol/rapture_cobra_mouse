using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Controls;

public sealed class AdjustmentDial : Control
{
    public static readonly StyledProperty<bool> IsHueProperty =
        AvaloniaProperty.Register<AdjustmentDial, bool>(nameof(IsHue));
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<AdjustmentDial, Color>(nameof(Color));
    public static readonly StyledProperty<int> DpiProperty =
        AvaloniaProperty.Register<AdjustmentDial, int>(nameof(Dpi));

    static AdjustmentDial()
    {
        AffectsRender<AdjustmentDial>(IsHueProperty, ColorProperty, DpiProperty);
        FocusableProperty.OverrideDefaultValue<AdjustmentDial>(true);
    }

    public bool IsHue
    {
        get => GetValue(IsHueProperty);
        set => SetValue(IsHueProperty, value);
    }

    public Color Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public int Dpi
    {
        get => GetValue(DpiProperty);
        set => SetValue(DpiProperty, value);
    }

    // A logarithmic scale gives the lower sensitivity settings room for precise adjustments.
    private const double dpiRatio = (double)CobraDpiProtocol.MaximumDpi / CobraDpiProtocol.MinimumDpi;
    private double fraction => IsHue ? Color.ToHsv().H / 360 :
        Math.Log(Math.Clamp((double)Dpi / CobraDpiProtocol.MinimumDpi, 1, dpiRatio), dpiRatio);

    private Point Position(double amount, double radius)
    {
        double angle = (IsHue ? -90 - amount * 360 : 130 + amount * 280) * Math.PI / 180;
        return new Point(200 + radius * Math.Cos(angle), 200 + radius * Math.Sin(angle));
    }

    private Color Tint(double amount) => IsHue
        ? new HsvColor(1, amount * 360, 1, 1).ToRgb()
        : Color.FromRgb(255, (byte)(184 - 132 * amount), (byte)(15 + 60 * amount));

    public override void Render(DrawingContext context)
    {
        context.DrawEllipse(Brushes.Transparent, null, new Point(200, 200), 199, 199);
        double value = fraction;
        double radius = IsHue ? 164 : 175;

        for (int i = 0; i <= 80; i++)
        {
            double t = i / 80.0;
            IBrush brush = IsHue || t <= value ? new SolidColorBrush(Tint(t)) : Brushes.DimGray;
            context.DrawLine(new Pen(brush, 1), Position(t, 184), Position(t, i % 5 == 0 ? 198 : 191));
        }

        if (IsHue)
        {
            DrawSpectrum(context, radius);
        }
        else
        {
            DrawSensitivity(context, radius, value);
        }
        Point tip = Position(value, radius);
        double size = IsHue ? 11 : 4;
        context.DrawEllipse(new SolidColorBrush(Tint(value)), new Pen(Brushes.White, 2), tip, size, size);
    }

    private void DrawSensitivity(DrawingContext context, double radius, double value)
    {
        StreamGeometry Track(double extent)
        {
            StreamGeometry path = new();
            using StreamGeometryContext writer = path.Open();
            writer.BeginFigure(Position(0, radius), false);
            writer.ArcTo(Position(extent, radius), new Size(radius, radius), 0,
                extent * 280 > 180, SweepDirection.Clockwise);
            writer.EndFigure(false);
            return path;
        }

        context.DrawGeometry(null, new Pen(new SolidColorBrush(0x44787882), 3), Track(1));
        if (value <= 0)
        {
            return;
        }

        StreamGeometry arc = Track(value);
        LinearGradientBrush gradient = new()
        {
            StartPoint = new RelativePoint(0, 0.85, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.15, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Tint(0), 0), new GradientStop(Tint(1), 1) }
        };
        for (int layer = 12; layer >= 0; layer--)
        {
            using DrawingContext.PushedState opacity = context.PushOpacity(layer == 0 ? 1 : 0.14 / layer);
            context.DrawGeometry(null, new Pen(gradient, 3 + layer * 3, lineCap: PenLineCap.Round), arc);
        }
    }

    private void DrawSpectrum(DrawingContext context, double radius)
    {
        for (int layer = 3; layer >= 0; layer--)
        {
            using DrawingContext.PushedState opacity = context.PushOpacity(layer == 0 ? 1 : 0.045);
            for (int i = 0; i < 180; i++)
            {
                double t = i / 180.0;
                Pen pen = new(new SolidColorBrush(Tint(t)), 15 + layer * 9, lineCap: PenLineCap.Round);
                context.DrawLine(pen, Position(t, radius), Position((i + 1) / 180.0, radius));
            }
        }
    }

    private void Adjust(double value)
    {
        if (IsHue)
        {
            HsvColor hsv = Color.ToHsv();
            SetCurrentValue(ColorProperty, new HsvColor(1, (value * 360 + 360) % 360,
                hsv.S == 0 ? 1 : hsv.S, hsv.V == 0 ? 1 : hsv.V).ToRgb());
        }
        else
        {
            double dpi = CobraDpiProtocol.MinimumDpi * Math.Pow(dpiRatio, Math.Clamp(value, 0, 1));
            SetCurrentValue(DpiProperty, DpiStageViewModel.Snap((int)Math.Round(dpi)));
        }
    }

    private void Drag(Point point)
    {
        double angle = Math.Atan2(point.Y - 200, point.X - 200) * 180 / Math.PI;
        if (IsHue)
        {
            Adjust((-90 - angle) / 360);
        }
        else
        {
            double sweep = (angle + 230) % 360;
            Adjust(sweep > 320 ? 0 : sweep / 280);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Point point = e.GetPosition(this);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && new Vector(point.X - 200, point.Y - 200).Length > 126)
        {
            e.Pointer.Capture(this);
            Drag(point);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
        {
            Drag(e.GetPosition(this));
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Left or Key.Down or Key.Right or Key.Up)
        {
            int direction = e.Key is Key.Right or Key.Up ? 1 : -1;
            if (IsHue)
            {
                Adjust(fraction + direction / 360.0);
            }
            else
            {
                SetCurrentValue(DpiProperty, DpiStageViewModel.NextDpi(Dpi, direction));
            }
            e.Handled = true;
        }
    }
}
