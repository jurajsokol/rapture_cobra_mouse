using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Rapture.Ui.Controls;

// Match the slider thumb's travel between hardware levels starting at one.
public sealed class LevelTicks : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<LevelTicks, double>(nameof(Value));

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<LevelTicks, double>(nameof(Maximum), 8);

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    static LevelTicks()
    {
        AffectsRender<LevelTicks>(ValueProperty, MaximumProperty);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Maximum <= 1 || !double.IsFinite(Maximum))
        {
            return;
        }

        for (int level = 1; level <= Maximum; level++)
        {
            if (level != Value)
            {
                Point center = new(Bounds.Width * (level - 1) / (Maximum - 1), Bounds.Height / 2);
                context.DrawEllipse(level < Value ? Brushes.White : Brushes.Silver, null, center, 2.6, 2.6);
            }
        }
    }
}
