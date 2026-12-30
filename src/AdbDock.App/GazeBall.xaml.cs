using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AdbDock.Core;

namespace AdbDock.App;

internal partial class GazeBall : Viewbox
{
    private DockSkin skin;
    private Vector gaze;

    public GazeBall() => InitializeComponent();

    internal DockSkin Skin
    {
        get => skin;
        set
        {
            if (skin == value) return;
            skin = value;
            var linked = DockTheme.For(skin).Linked;
            Artwork.Width = linked ? 128 : 100;
            Artwork.Height = linked ? 104 : 100;
            Orbs.Visibility = linked ? Visibility.Collapsed : Visibility.Visible;
            Train.Visibility = skin == DockSkin.Train ? Visibility.Visible : Visibility.Collapsed;
            Caterpillar.Visibility = skin == DockSkin.Caterpillar ? Visibility.Visible : Visibility.Collapsed;
            Submarine.Visibility = skin == DockSkin.Submarine ? Visibility.Visible : Visibility.Collapsed;
            Space.Visibility = skin == DockSkin.Space ? Visibility.Visible : Visibility.Collapsed;
            Pixel.Visibility = skin == DockSkin.Pixel ? Visibility.Visible : Visibility.Collapsed;
            Grape.Visibility = skin == DockSkin.Grape ? Visibility.Visible : Visibility.Collapsed;
            Peach.Visibility = skin == DockSkin.Peach ? Visibility.Visible : Visibility.Collapsed;
            DrawGaze();
        }
    }

    internal void Configure(DockTheme theme, bool horizontal)
    {
        Skin = theme.Skin;
        Width = theme.Linked ? 32 : 24;
        Height = theme.Linked ? 26 : 24;
        LayoutTransform = theme.Linked && !horizontal && Skin != DockSkin.Caterpillar
            ? new RotateTransform(90) : Transform.Identity;
        if (!horizontal && Skin == DockSkin.Caterpillar) Width = 26;
    }

    // The soft center prevents a sudden flip when the cursor crosses the ball.
    internal bool LookAt(Point cursor, bool smooth = false)
    {
        var delta = cursor - new Point(ActualWidth / 2, ActualHeight / 2);
        var target = delta / Math.Max(Math.Max(1, ActualWidth * .68), delta.Length);
        var distance = (target - gaze).Length;
        if (smooth && distance < .002)
        {
            if (skin == DockSkin.Train && SystemParameters.ClientAreaAnimation) DrawSmoke(true);
            return false;
        }
        var moving = smooth && distance > .02;
        gaze = moving ? gaze + (target - gaze) * .58 : target;
        DrawGaze(smooth && SystemParameters.ClientAreaAnimation);
        return moving;
    }

    // Reuse the gaze timer for a gentle drift. Keep the plume within the head's footprint.
    private void DrawSmoke(bool animate)
    {
        var phase = animate ? Environment.TickCount64 * .005 : 0;
        var distance = 38 / Math.Max(1, -gaze.Y * 1.65);
        void Puff(TranslateTransform puff, double part, double offset)
        {
            var drift = animate ? Math.Sin(phase - offset) * part * 4 : 0;
            puff.X = gaze.X * distance * part - gaze.Y * drift;
            puff.Y = gaze.Y * distance * part + gaze.X * drift;
        }
        Puff(SmokeNear, .22, 0);
        Puff(SmokeMid, .57, 1);
        Puff(SmokeFar, 1, 2);
    }

    private void DrawGaze(bool animate = false)
    {
        void Shift(TranslateTransform transform, double x, double y)
        {
            transform.X = gaze.X * x;
            transform.Y = gaze.Y * y;
        }

        switch (skin)
        {
            case DockSkin.Train:
                DrawSmoke(animate);
                break;
            case DockSkin.Caterpillar:
                Shift(BugEyes, 10, 10);
                break;
            case DockSkin.Submarine:
                BeamAngle.Angle = Math.Atan2(gaze.Y, gaze.X) * 180 / Math.PI;
                break;
            case DockSkin.Space:
                RadarAngle.Angle = Math.Atan2(gaze.Y, gaze.X) * 180 / Math.PI;
                break;
            case DockSkin.Pixel:
                Shift(VisorMotion, 6, 6);
                Shift(LedMotion, 4.5, 4.5);
                break;
            case DockSkin.Grape:
                Shift(GrapeMotion, 5, 5);
                Shift(PupilMotion, 5, 6.4);
                break;
            case DockSkin.Peach:
                Shift(PeachMotion, 11, 11);
                break;
        }
    }
}
