using System.Windows;
using System.Windows.Media;
using AdbDock.Core;

namespace AdbDock.App;

// A 32×26 segment or a 14×26 tail. Only the decoration rotates, never the device ID.
internal sealed class DockTile : FrameworkElement
{
    public static readonly DependencyProperty SkinProperty = DependencyProperty.Register(nameof(Skin),
        typeof(DockSkin), typeof(DockTile), new FrameworkPropertyMetadata(DockSkin.Pixel, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill),
        typeof(Brush), typeof(DockTile), new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));
    public DockSkin Skin { get => (DockSkin)GetValue(SkinProperty); set => SetValue(SkinProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    internal bool Tail { get; init; }

    private static readonly Brush Steel = Palette.Brush("#294461"), Silver = Palette.Brush("#DFECFF"),
        Rose = Palette.Brush("#F04F43"), Gold = Palette.Brush("#FFC442"), Bark = Palette.Brush("#674124"),
        Leaf = Palette.Brush("#68AD33"), Sea = Palette.Brush("#135480"), Lilac = Palette.Brush("#A594FB"),
        Shine = Palette.Brush("#98FFFFFF"), Shadow = Palette.Brush("#3807243F");

    protected override void OnRender(DrawingContext dc)
    {
        var theme = DockTheme.For(Skin);
        if (!theme.Linked)
        {
            dc.DrawRoundedRectangle(Fill, null, new Rect(RenderSize), theme.TileRadius.TopLeft, theme.TileRadius.TopLeft);
            return;
        }

        var vertical = Tail ? ActualWidth > ActualHeight : ActualWidth < ActualHeight;
        if (vertical) dc.PushTransform(new MatrixTransform(0, 1, -1, 0, ActualWidth, 0));
        var length = Tail ? 14 : 32;
        dc.PushTransform(new ScaleTransform((vertical ? ActualHeight : ActualWidth) / length,
            (vertical ? ActualWidth : ActualHeight) / 26));

        void Box(Brush color, double x, double y, double w, double h, double r = 0) =>
            dc.DrawRoundedRectangle(color, null, new Rect(x, y, w, h), r, r);
        void Dot(Brush color, double x, double y, double r) => dc.DrawEllipse(color, null, new Point(x, y), r, r);
        void Shape(Brush color, string path) => dc.DrawGeometry(color, null, Geometry.Parse(path));

        if (Tail)
        {
            switch (Skin)
            {
                case DockSkin.Train:
                    Box(Steel, 3, 18, 11, 3);
                    Box(Rose, 4, 6, 3, 13, 1);
                    Box(Rose, 2, 5, 10, 6, 1);
                    Box(Brushes.White, 5, 7, 4, 2);
                    Dot(Steel, 8, 22, 2.5);
                    break;
                case DockSkin.Caterpillar:
                    Shape(Leaf, "M15,14 Q3,16 2,3 Q14,4 15,14 M15,14 Q4,11 2,22 Q13,22 15,14");
                    Shape(Shine, "M5,6 L14,14 L11,13 M5,19 L14,14 L10,15");
                    break;
                case DockSkin.Submarine:
                    Box(Gold, 6, 11, 9, 4, 2);
                    Dot(Gold, 7, 8, 3); Dot(Gold, 7, 18, 3);
                    Dot(Silver, 7, 13, 2.5); Dot(Shine, 2, 4, 1.4); Dot(Shine, 2, 14, 1);
                    break;
                case DockSkin.Space:
                    Shape(Rose, "M14,5 L0,13 14,21 Z");
                    Shape(Gold, "M14,8 L4,13 14,18 Z");
                    Shape(Brushes.White, "M14,10 L8,13 14,16 Z");
                    Dot(Silver, 3, 4, 1); Dot(Lilac, 5, 20, 1);
                    break;
            }
        }
        else
        {
            // Span the existing four-DIP space without enlarging the hit target.
            switch (Skin)
            {
                case DockSkin.Train:
                    Box(Steel, -2, 16, 36, 3, 1);
                    Box(Steel, .5, 2, 31, 19, 3);
                    Box(Fill, 1.5, 3, 29, 16, 2);
                    Box(Steel, 0, 1, 32, 3, 1.5);
                    Box(Shine, 3, 4, 26, 1);
                    foreach (int x in new[] { 7, 25 }) { Dot(Steel, x, 22, 4); Dot(Silver, x, 22, 1.6); }
                    break;
                case DockSkin.Caterpillar:
                    Box(Leaf, -2, 9, 36, 10, 5);
                    Dot(Bark, 8, 23, 2.6); Dot(Bark, 24, 23, 2.6);
                    Box(Shadow, .5, 1, 31, 23, 12);
                    Box(Fill, .5, 0, 31, 22.5, 11);
                    Box(Shine, 8, 2, 11, 2, 1); Dot(Shine, 22, 3, 1);
                    break;
                case DockSkin.Submarine:
                    Box(Gold, -2, 11, 36, 4);
                    Box(Gold, 0, .5, 32, 25, 12);
                    Box(Sea, 1.5, 2, 29, 22, 11);
                    Box(Fill, 3, 3.5, 26, 19, 9.5);
                    Box(Shine, 10, 4, 12, 1.5, .75);
                    Dot(Brushes.White, 1.6, 13, 1); Dot(Brushes.White, 30.4, 13, 1);
                    break;
                case DockSkin.Space:
                    Box(Lilac, -2, 10, 36, 6); Box(Silver, -2, 12, 36, 2);
                    Shape(Lilac, "M0,7 L6,1 H26 L32,7 V19 L26,25 H6 L0,19 Z");
                    Shape(Silver, "M0,7 L6,1 H26 L32,7 V17 L26,23 H6 L0,17 Z");
                    Box(Steel, 2, 3, 28, 19, 5); Box(Fill, 3, 4, 26, 17, 4);
                    Box(Brushes.White, 10, 23, 12, 1.5, .75);
                    break;
            }
        }
        dc.Pop();
        if (vertical) dc.Pop();
    }
}
