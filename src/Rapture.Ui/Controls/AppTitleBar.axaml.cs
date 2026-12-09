using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Rapture.Ui.Controls;

// The shared title bar. It follows the window it is placed in: the caption buttons and header colors appear
// when that window extends its client area into the decorations, and the caption glyphs dim while the
// window is inactive.
public partial class AppTitleBar : UserControl
{
    public static readonly StyledProperty<string?> BrandTextProperty =
        AvaloniaProperty.Register<AppTitleBar, string?>(nameof(BrandText));
    public static readonly StyledProperty<Geometry?> LogoDataProperty =
        AvaloniaProperty.Register<AppTitleBar, Geometry?>(nameof(LogoData));
    public static readonly StyledProperty<object?> StartContentProperty =
        AvaloniaProperty.Register<AppTitleBar, object?>(nameof(StartContent));
    public static readonly StyledProperty<object?> EndContentProperty =
        AvaloniaProperty.Register<AppTitleBar, object?>(nameof(EndContent));
    public static readonly DirectProperty<AppTitleBar, bool> IsCustomCaptionProperty =
        AvaloniaProperty.RegisterDirect<AppTitleBar, bool>(nameof(IsCustomCaption), titleBar => titleBar.IsCustomCaption);
    public static readonly DirectProperty<AppTitleBar, bool> IsWindowActiveProperty =
        AvaloniaProperty.RegisterDirect<AppTitleBar, bool>(nameof(IsWindowActive), titleBar => titleBar.IsWindowActive);

    private Window? window;
    private bool isCustomCaption;
    private bool isWindowActive = true;

    public AppTitleBar()
    {
        InitializeComponent();
    }

    // Brand name next to the logo, for example "Rapture".
    public string? BrandText
    {
        get => GetValue(BrandTextProperty);
        set => SetValue(BrandTextProperty, value);
    }

    // Logo drawn with the accent stroke (usually {StaticResource Icon.Logo}); hidden when null.
    public Geometry? LogoData
    {
        get => GetValue(LogoDataProperty);
        set => SetValue(LogoDataProperty, value);
    }

    // App-specific content beside the brand (for example a battery indicator).
    public object? StartContent
    {
        get => GetValue(StartContentProperty);
        set => SetValue(StartContentProperty, value);
    }

    // App-specific content before the caption buttons (pickers, theme toggle, links).
    public object? EndContent
    {
        get => GetValue(EndContentProperty);
        set => SetValue(EndContentProperty, value);
    }

    // True when the hosting window draws its own caption (ExtendClientAreaToDecorationsHint).
    public bool IsCustomCaption
    {
        get => isCustomCaption;
        private set => SetAndRaise(IsCustomCaptionProperty, ref isCustomCaption, value);
    }

    // Whether the hosting window is the active window.
    public bool IsWindowActive
    {
        get => isWindowActive;
        private set => SetAndRaise(IsWindowActiveProperty, ref isWindowActive, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        window = TopLevel.GetTopLevel(this) as Window;
        if (window is not null)
        {
            window.PropertyChanged += OnWindowPropertyChanged;
        }
        UpdateFromWindow();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (window is not null)
        {
            window.PropertyChanged -= OnWindowPropertyChanged;
            window = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.ExtendClientAreaToDecorationsHintProperty || e.Property == WindowBase.IsActiveProperty)
        {
            UpdateFromWindow();
        }
    }

    private void UpdateFromWindow()
    {
        IsCustomCaption = window?.ExtendClientAreaToDecorationsHint ?? false;
        IsWindowActive = window?.IsActive ?? true;
    }

    private void OnCaptionMinimize(object? sender, RoutedEventArgs e)
    {
        if (window is not null)
        {
            window.WindowState = WindowState.Minimized;
        }
    }

    private void OnCaptionMaximize(object? sender, RoutedEventArgs e)
    {
        if (window is not null)
        {
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    private void OnCaptionClose(object? sender, RoutedEventArgs e)
    {
        window?.Close();
    }
}
