using System;
using System.Collections.Generic;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Nightblade.Device;

namespace Nightblade.ViewModels;

public partial class LightingEffectEditor : ObservableObject
{
    [ObservableProperty]
    private int brightness = 16;

    [ObservableProperty]
    private int speed = 12;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewColor))]
    private Color color = Colors.CornflowerBlue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(PreviewColor))]
    private bool multicolor;

    [ObservableProperty]
    private NightbladeLightingDirection direction;

    public LightingEffectEditor(NightbladeLightingMode mode, string name, bool supportsColor = true,
        bool supportsSpeed = true, bool multicolor = true, params NightbladeLightingDirection[] directions)
    {
        Mode = mode;
        Name = name;
        SupportsColor = supportsColor;
        SupportsSpeed = supportsSpeed;
        this.multicolor = multicolor;
        Directions = Array.AsReadOnly(directions);
        if (directions.Length > 0)
        {
            direction = directions[0];
        }
    }

    public NightbladeLightingMode Mode { get; }
    public string Name { get; }
    public bool SupportsColor { get; }
    public bool SupportsSpeed { get; }
    public IReadOnlyList<NightbladeLightingDirection> Directions { get; }
    public bool SupportsDirection => Directions.Count > 0;
    public bool SupportsBrightness => Mode != NightbladeLightingMode.Off;
    public bool IsCustom => Mode == NightbladeLightingMode.Custom;
    public bool IsSpectrum => Mode == NightbladeLightingMode.Spectrum;
    public bool CanChooseColor => SupportsColor && !Multicolor;
    public Color? PreviewColor => Mode == NightbladeLightingMode.Off ? Colors.Black : CanChooseColor ? Color : null;

    public NightbladeLightingEffect CreateSettings() =>
        new(Mode, (byte)Brightness, (byte)Speed, new NightbladeRgbColor(Color.R, Color.G, Color.B), Multicolor, Direction);
}
