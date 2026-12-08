using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Svg.Skia;

namespace Nightblade.Controls;

internal static class SpectrumLightingMask
{
    public static IBrush Create()
    {
        using Stream asset = AssetLoader.Open(new Uri("avares://Nightblade/Assets/keyboard.svg"));
        XElement artwork = XElement.Load(asset);
        XNamespace svg = artwork.Name.Namespace;
        XElement keys = artwork.Elements(svg + "g").Single(group => (string?)group.Attribute("id") == "keys");
        XElement spaceLight = artwork.Elements(svg + "rect").Single(element =>
            (string?)element.Attribute("id") == "space-light");

        // Keycaps hide the portion of the glow that sits behind their faces in the artwork.
        double[] viewBox = KeyboardLayout.Default.ViewBox;
        XElement capCutouts = new(svg + "mask",
            new XAttribute("id", "cap-cutouts"), new XAttribute("maskUnits", "userSpaceOnUse"),
            new XAttribute("x", viewBox[0]), new XAttribute("y", viewBox[1]),
            new XAttribute("width", viewBox[2]), new XAttribute("height", viewBox[3]),
            new XElement(svg + "rect", new XAttribute("x", viewBox[0]), new XAttribute("y", viewBox[1]),
                new XAttribute("width", viewBox[2]), new XAttribute("height", viewBox[3]),
                new XAttribute("fill", "white")),
            keys.Descendants(svg + "rect").Where(element => (string?)element.Attribute("class") == "cap")
                .Select(element => WithFill(element, "black")));
        XElement glow = new(svg + "g", new XAttribute("mask", "url(#cap-cutouts)"),
            keys.Descendants(svg + "rect").Where(element => (string?)element.Attribute("class") is "halo" or "glow")
                .Select(element => WithFill(element, "white")));
        XElement mask = new(svg + "svg", artwork.Attributes(), new XElement(svg + "defs", capCutouts), glow,
            keys.Descendants(svg + "text").Where(element => (string?)element.Attribute("class") == "legend")
                .Select(element => WithFill(element, "white")),
            WithFill(spaceLight, "white"));

        using SvgSource source = SvgSource.LoadFromSvg(mask.ToString(SaveOptions.DisableFormatting));
        SvgImage image = new() { Source = source };
        PixelSize pixels = PixelSize.FromSize(image.Size, 2);
        RenderTargetBitmap bitmap = new(pixels, new Vector(192, 192));
        using (DrawingContext drawing = bitmap.CreateDrawingContext())
        {
            Rect bounds = new(image.Size);
            drawing.DrawImage(image, bounds, bounds);
        }

        return new ImageBrush(bitmap) { Stretch = Stretch.Fill };
    }

    private static XElement WithFill(XElement original, string fill)
    {
        XElement copy = new(original);
        copy.SetAttributeValue("fill", fill);
        return copy;
    }
}
