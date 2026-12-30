using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AdbDock.Core;
using static AdbDock.App.Palette;

namespace AdbDock.App;

// The rail, its settings preview and all open panels share the same frozen brushes.
internal sealed record DockTheme
{
    internal sealed record Status(Brush Tile, Brush Strip, Brush Text, Brush Tint);

    private static readonly DockTheme Pixel = new()
    {
        Skin = DockSkin.Pixel, Name = "像素机仔",
        Rail = Gradient("#31435E", "#101D32"), Rim = Brush("#56708C"),
        Accent = Brush("#65E8FF"), AccentTint = Brush("#163F54"),
        Surface = Brush("#101B2B"), Header = Brush("#182941"), Card = Brush("#1B2D44"),
        Line = Brush("#334C65"), Ink = Brush("#EEF7FF"), Muted = Brush("#AEC4D9"),
        TileInk = Brush("#09223B"), LabelFont = new("Consolas"), TileRadius = new(5), Radius = 10,
        Online = new(Brush("#52EFBC"), Brush("#00ED9A"), Brush("#5DE7BE"), Brush("#12463F")),
        Unauthorized = new(Brush("#FFCB5D"), Brush("#FFB800"), Brush("#FFCF6A"), Brush("#4B3921")),
        Offline = new(Brush("#AABCD0"), Brush("#90A8C8"), Brush("#B9C9DC"), Brush("#34455C")),
        Error = new(Brush("#FF889C"), Brush("#FF4063"), Brush("#FF97AA"), Brush("#472639"))
    };

    private static readonly DockTheme Grape = new()
    {
        Skin = DockSkin.Grape, Name = "紫葡萄",
        Rail = Gradient("#FBF8FF", "#DFD4FF"), Rim = Brush("#B5A0F3"),
        Accent = Brush("#6841CB"), AccentTint = Brush("#EAE2FF"),
        Surface = Brush("#F9F7FF"), Header = Brush("#F1EBFF"), Card = Brushes.White,
        Line = Brush("#E1D9F6"), Ink = Brush("#30234B"), Muted = Brush("#706386"),
        TileInk = Brush("#322151"), LabelFont = new("Segoe UI"), TileRadius = new(9), Radius = 14,
        Online = new(Brush("#82E5BC"), Brush("#00CA7E"), Brush("#126950"), Brush("#DFF8ED")),
        Unauthorized = new(Brush("#FFD475"), Brush("#FFAA00"), Brush("#865800"), Brush("#FFF0CB")),
        Offline = new(Brush("#C6C5D9"), Brush("#86859E"), Brush("#6A6581"), Brush("#EDEBF6")),
        Error = new(Brush("#FF98AE"), Brush("#F33D68"), Brush("#B23758"), Brush("#FFE5EF"))
    };

    private static readonly DockTheme Peach = new()
    {
        Skin = DockSkin.Peach, Name = "蜜桃团子",
        Rail = Gradient("#FFF8E9", "#FFDCD5"), Rim = Brush("#F6AC9A"),
        Accent = Brush("#C04442"), AccentTint = Brush("#FFDED4"),
        Surface = Brush("#FFF9F4"), Header = Brush("#FFEDE5"), Card = Brushes.White,
        Line = Brush("#F3D9CA"), Ink = Brush("#492E32"), Muted = Brush("#86605B"),
        TileInk = Brush("#472D2C"), LabelFont = new("Trebuchet MS"), TileRadius = new(13), Radius = 18,
        Online = new(Brush("#98E4AD"), Brush("#13CC72"), Brush("#196A48"), Brush("#DCF6E2")),
        Unauthorized = new(Brush("#FFBD66"), Brush("#FF941C"), Brush("#90510B"), Brush("#FFECCA")),
        Offline = new(Brush("#D2C9C6"), Brush("#968D91"), Brush("#745F60"), Brush("#F6ECE7")),
        Error = new(Brush("#FF9096"), Brush("#F73A4E"), Brush("#B72C42"), Brush("#FFDEDF"))
    };

    private static readonly DockTheme Train = Peach with
    {
        Skin = DockSkin.Train, Name = "蒸汽小火车",
        Rail = Gradient("#EDF7FF", "#AAD9E9"), Rim = Brush("#7FAAC6"),
        Accent = Brush("#C43332"), AccentTint = Brush("#FFE7DD"),
        Surface = Brush("#F6FAFD"), Header = Brush("#E4F1F9"), Line = Brush("#CEDEEC"),
        Ink = Brush("#1B3651"), Muted = Brush("#526B82"), TileInk = Brush("#112F46"),
        LabelFont = new("Consolas"), TileRadius = new(5), Radius = 10,
        Online = new(Brush("#73E4A5"), Brush("#0BC677"), Brush("#116B4B"), Brush("#DAF7E9")),
        Unauthorized = new(Brush("#FFCD61"), Brush("#FFA300"), Brush("#875102"), Brush("#FFF0CB")),
        Offline = new(Brush("#B8CADA"), Brush("#7E92A5"), Brush("#4A6579"), Brush("#E3EFF6"))
    };

    private static readonly DockTheme Caterpillar = Peach with
    {
        Skin = DockSkin.Caterpillar, Name = "毛毛虫",
        Rail = Gradient("#FFFFE7", "#E5F5B9"), Rim = Brush("#A0C559"),
        Accent = Brush("#487619"), AccentTint = Brush("#DCF3B6"),
        Surface = Brush("#FBFFEF"), Header = Brush("#EDF8D6"), Line = Brush("#DDEBC5"),
        Ink = Brush("#263C24"), Muted = Brush("#596E44"), TileInk = Brush("#16391F"),
        Online = new(Brush("#99E85E"), Brush("#65D32B"), Brush("#36680B"), Brush("#E5FAD2")),
        Unauthorized = new(Brush("#FFDA56"), Brush("#F8B500"), Brush("#875E00"), Brush("#FFF3BE")),
        Offline = new(Brush("#C4CDC0"), Brush("#879585"), Brush("#606B60"), Brush("#E9EEE6"))
    };

    private static readonly DockTheme Submarine = Pixel with
    {
        Skin = DockSkin.Submarine, Name = "深海潜艇",
        Rail = Gradient("#10719B", "#052F56"), Rim = Brush("#50BADA"),
        Accent = Brush("#FFDC6C"), AccentTint = Brush("#0E506D"),
        Surface = Brush("#062840"), Header = Brush("#093851"), Card = Brush("#0F425E"),
        Line = Brush("#1E5977"), Muted = Brush("#ABD5E6"), TileRadius = new(12), Radius = 16,
        Online = Pixel.Online with { Tile = Brush("#60F2BE"), Strip = Brush("#0CE6A3") },
        Unauthorized = Pixel.Unauthorized with { Tile = Brush("#FFCF70"), Strip = Brush("#FFBB19") },
        Offline = Pixel.Offline with { Tile = Brush("#AAC5D4"), Strip = Brush("#8FAEBF") }
    };

    private static readonly DockTheme Space = Pixel with
    {
        Skin = DockSkin.Space, Name = "星际列车",
        Rail = Gradient("#382766", "#130F2C"), Rim = Brush("#A092F1"),
        Accent = Brush("#E6ADFF"), AccentTint = Brush("#47337B"),
        Surface = Brush("#1C1537"), Header = Brush("#2C2253"), Card = Brush("#30275B"),
        Line = Brush("#4C4074"), Muted = Brush("#C5BAE9"), TileRadius = new(7), Radius = 12,
        Online = Pixel.Online with { Tile = Brush("#74F6C6"), Strip = Brush("#30F6B6") },
        Unauthorized = Pixel.Unauthorized with { Tile = Brush("#FFDC77"), Strip = Brush("#FFCB44") },
        Offline = Pixel.Offline with { Tile = Brush("#BEBBD9"), Strip = Brush("#9B97BE") }
    };

    internal static DockTheme For(DockSkin skin) => skin switch
    {
        DockSkin.Grape => Grape, DockSkin.Peach => Peach, DockSkin.Train => Train,
        DockSkin.Caterpillar => Caterpillar, DockSkin.Submarine => Submarine, DockSkin.Space => Space, _ => Pixel
    };

    internal bool IsDark => Skin is DockSkin.Pixel or DockSkin.Submarine or DockSkin.Space;
    internal bool Linked => Skin is DockSkin.Train or DockSkin.Caterpillar or DockSkin.Submarine or DockSkin.Space;
    internal required DockSkin Skin { get; init; }
    internal required string Name { get; init; }
    internal required Brush Rail { get; init; }
    internal required Brush Rim { get; init; }
    internal required Brush Accent { get; init; }
    internal required Brush AccentTint { get; init; }
    internal required Brush Surface { get; init; }
    internal required Brush Header { get; init; }
    internal required Brush Card { get; init; }
    internal required Brush Line { get; init; }
    internal required Brush Ink { get; init; }
    internal required Brush Muted { get; init; }
    internal required Brush TileInk { get; init; }
    internal required FontFamily LabelFont { get; init; }
    internal required CornerRadius TileRadius { get; init; }
    internal required double Radius { get; init; }
    internal required Status Online { get; init; }
    internal required Status Unauthorized { get; init; }
    internal required Status Offline { get; init; }
    internal required Status Error { get; init; }

    internal Status ForDevice(DeviceRow row) => row.IsOnline ? Online : row.NeedsAuthorization ? Unauthorized : Offline;
    internal Brush Feedback(Brush tone) => tone == Green ? Online.Text : tone == Amber ? Unauthorized.Text :
        tone == Red ? Error.Text : tone == Gray ? Offline.Text : tone;

    internal void Apply(Window window)
    {
        var resources = window.Resources;
        if (resources["DockSurface"] == Surface) return;
        resources["DockSkin"] = Skin;
        if (window is not EdgeWindow)
            resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = window.FindResource("PanelScrollBar");
        resources["DockSurface"] = Surface;
        resources["DockHeader"] = Header;
        resources["DockCard"] = Card;
        resources["DockRim"] = Rim;
        resources["DockRadius"] = new CornerRadius(Radius);
        resources["DockTop"] = new CornerRadius(Radius, Radius, 0, 0);
        resources["DockBottom"] = new CornerRadius(0, 0, Radius, Radius);
        resources["TileRadius"] = TileRadius;
        resources["TileInk"] = TileInk;
        resources["LabelFont"] = LabelFont;
        resources["Ink"] = window.Foreground = Ink;
        resources["Muted"] = Muted;
        resources["Line"] = Line;
        resources["Accent"] = Accent;
        resources["AccentTint"] = AccentTint;
        resources["ButtonFace"] = Header;
        resources["ButtonRadius"] = TileRadius;
        resources["BadgePadding"] = Skin is DockSkin.Train or DockSkin.Caterpillar ? new Thickness(0, 0, 0, 4) : default(Thickness);
        resources["FocusRing"] = Accent;
    }

    internal FrameworkElement Grip(bool horizontal)
    {
        if (Linked) return new DockTile { Skin = Skin, Tail = true, Width = horizontal ? 14 : 26, Height = horizontal ? 26 : 14 };
        var grip = new StackPanel
        {
            Orientation = Skin == DockSkin.Grape ? Orientation.Horizontal : Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        if (!horizontal) grip.LayoutTransform = new RotateTransform(90);
        var bars = Skin == DockSkin.Grape;
        for (var i = 0; i < (bars ? 2 : 3); i++)
        {
            double size = Skin == DockSkin.Peach && i == 1 ? 5 : 3;
            grip.Children.Add(new Border
            {
                Width = bars ? 2 : size, Height = bars ? 14 : size, Background = Accent,
                Margin = new Thickness(1), CornerRadius = new CornerRadius(Skin == DockSkin.Pixel ? 0 : 3),
                HorizontalAlignment = HorizontalAlignment.Center, Opacity = i == 1 ? 1 : .7
            });
        }
        return grip;
    }

    private static Brush Gradient(string from, string to)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from),
            (Color)ColorConverter.ConvertFromString(to), 55);
        brush.Freeze();
        return brush;
    }
}
