using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AdbDock.Core;

namespace AdbDock.App;

internal partial class EdgeWindow : Window
{
    private readonly AppSettings settings;
    private readonly MainViewModel model;
    private readonly MainWindow host;
    private bool menuOpen;
    private bool keyboardNavigation;
    private bool draggingEdge;
    private NativePoint? pressStart;
    private NativeRect pressBounds;
    private string? edgeSignature;
    private bool edgeRetracted;
    private readonly DispatcherTimer edgeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer gazeTimer = new(DispatcherPriority.Background);
    private static readonly TimeSpan MovingInterval = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(90);

    internal EdgeWindow(MainWindow host, AppSettings settings, MainViewModel model)
    {
        this.host = host;
        this.settings = settings;
        this.model = model;
        InitializeComponent();
        EdgeBall.IsVisibleChanged += (_, _) =>
        {
            if (!EdgeBall.IsVisible || host.Exiting) { gazeTimer.Stop(); return; }
            gazeTimer.Interval = MovingInterval;
            gazeTimer.Start();
        };
        gazeTimer.Tick += (_, _) => FollowCursor();
        Icon = host.Icon;
        Closing += (_, e) => { if (!host.Exiting) e.Cancel = true; };
        IsVisibleChanged += (_, _) => UpdateEdgeTimer();
        MouseEnter += (_, _) => edgeTimer.Stop();
        edgeTimer.Tick += (_, _) =>
        {
            edgeTimer.Stop();
            if (CanRetractEdge() && !Desktop.Bounds(this).Contains(Desktop.Cursor))
                SetEdgeRetracted(true);
        };
        MouseLeave += (_, _) => UpdateEdgeTimer();
        Deactivated += (_, _) => UpdateEdgeTimer();
        PreviewMouseMove += (_, _) => keyboardNavigation = false;
        PreviewMouseDown += (_, _) => keyboardNavigation = false;
        SourceInitialized += (_, _) =>
        {
            Desktop.ToolWindow(this);
            HwndSource.FromHwnd(Desktop.Handle(this))?.AddHook(WindowMessage);
        };
    }

    private nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message is 0x02E0 or 0x007E || (message == 0x001A && wParam == 0x002F))
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (IsVisible) RenderEdge(); });
        return 0;
    }

    private void FollowCursor()
    {
        if (!EdgeBall.IsVisible || !EdgeBall.IsArrangeValid || PresentationSource.FromVisual(EdgeBall) is null) return;
        // Screen coordinates also track the cursor over other applications and monitors.
        var cursor = Desktop.Cursor;
        var local = EdgeBall.PointFromScreen(new Point(cursor.X, cursor.Y));
        var interval = EdgeBall.LookAt(local, smooth: true) ? MovingInterval : IdleInterval;
        if (gazeTimer.Interval != interval) gazeTimer.Interval = interval;
    }

    internal void Refresh()
    {
        if (host.Exiting) { edgeTimer.Stop(); gazeTimer.Stop(); return; }
        if (!settings.ShowFloatingTab)
        {
            if (pressStart is not null) FinishPress(true);
            if (IsVisible) Hide();
            return;
        }
        Topmost = settings.Topmost;
        if (settings.FloatingTab is null)
        {
            var work = Desktop.WorkArea(host);
            settings.FloatingTab = new(DockSide.Right, work.Right - 1, work.Top + work.Height / 3);
        }
        if (!IsVisible)
        {
            new WindowInteropHelper(this).EnsureHandle();
            RenderEdge();
            Show();
        }
        RenderEdge();
        UpdateEdgeTimer();
    }

    internal void DockAt(FloatingTabPlacement placement)
    {
        settings.FloatingTab = placement;
        SetEdgeRetracted(false);
        RenderEdge();
        RememberVisibleTab();
    }

    private void EdgeArrowClick(object sender, RoutedEventArgs e) => host.ShowFromTray();
    private void OpenSettings(object sender, RoutedEventArgs e) => host.OpenSettings(sender, e);
    private async void ExitClick(object sender, RoutedEventArgs e) => await host.ExitAsync();
    private void ContextMenuOpened(object sender, RoutedEventArgs e) { menuOpen = true; UpdateEdgeTimer(); }
    private void ContextMenuClosed(object sender, RoutedEventArgs e) { menuOpen = false; UpdateEdgeTimer(); }

    private bool CanRetractEdge() => !edgeRetracted && settings.AutoHideEdge &&
        IsVisible && !host.Exiting && !IsMouseOver && pressStart is null && !menuOpen &&
        !IsMouseCaptureWithin && !(keyboardNavigation && IsActive && IsKeyboardFocusWithin);

    private void UpdateEdgeTimer()
    {
        if (edgeRetracted && !settings.AutoHideEdge) SetEdgeRetracted(false);
        edgeTimer.IsEnabled = CanRetractEdge();
    }

    private void RevealEdge(object sender, MouseEventArgs e) => SetEdgeRetracted(false);

    private void SetEdgeRetracted(bool retracted)
    {
        if (!IsVisible || edgeRetracted == retracted) return;
        edgeTimer.Stop();
        edgeRetracted = retracted;
        EdgeStrip.Visibility = retracted ? Visibility.Visible : Visibility.Collapsed;
        EdgePanel.Visibility = retracted ? Visibility.Collapsed : Visibility.Visible;
        Frame.BorderThickness = new Thickness(retracted ? 0 : 1);
        RenderEdge();
        if (!retracted) UpdateEdgeTimer();
    }

    private void RenderEdge()
    {
        if (Desktop.Handle(this) == 0 || pressStart is not null || settings.FloatingTab is not { } placement) return;
        settings.Side = placement.Side;
        var work = Desktop.WorkArea(new NativePoint { X = placement.X, Y = placement.Y });
        var scale = Desktop.Scale(this);
        RenderEdgeAt(placement, work, scale);
        // The HWND can change DPI when it enters the destination. Reapply the original anchor before saving it.
        var destinationScale = Desktop.Scale(this);
        if (destinationScale != scale) RenderEdgeAt(placement, work, destinationScale);
    }

    private const int EdgeThickness = 30;
    private const int StripThickness = 10;
    private const int TileThickness = EdgeThickness - 4; // One DIP each for frame and padding per side.
    private const int TileLength = 32;

    private void RenderEdgeAt(FloatingTabPlacement placement, NativeRect work, double scale)
    {
        var horizontal = settings.Side is DockSide.Top or DockSide.Bottom;
        const int compactBase = 14 + TileLength + 6; // Grip, expand button, frame and insets.
        const int slot = TileLength + 4;
        var start = horizontal ? work.Left : work.Top;
        var end = horizontal ? work.Right : work.Bottom;
        var minimumLength = (int)Math.Round((compactBase + slot) * scale);
        var anchor = Math.Clamp(horizontal ? placement.X : placement.Y, start, Math.Max(start, end - minimumLength));
        var axisLength = (end - anchor) / scale;
        // A +N entry uses one complete device slot, including at a short edge.
        var slots = Math.Clamp((int)((axisLength - compactBase) / slot), 1, 6);
        var capacity = Math.Min(5, slots);
        if (model.EdgeDevices.Count > capacity) capacity = Math.Min(5, slots - 1);
        var rows = model.EdgeDevices.Take(capacity).ToArray();
        var extra = model.EdgeDevices.Count - rows.Length;
        var signature = $"{settings.Skin}:{settings.Side}:{capacity}:{settings.ShowEdgeIcons}:{model.AdbAvailable}:{model.Aggregate}:" +
            string.Join("|", model.EdgeDevices.Select(r => r.Tooltip + host.HasPanel(r.Serial)));
        if (signature != edgeSignature)
        {
            edgeSignature = signature;
            RenderEdgeContents(horizontal, rows, extra);
        }
        // Reduce the native hit area too, keeping the exact same anchor and length on all four sides.
        var thickness = edgeRetracted ? StripThickness : EdgeThickness;
        Width = Math.Min(horizontal ? compactBase + EdgeDevices.Children.Count * slot : thickness, work.Width / scale);
        Height = Math.Min(horizontal ? thickness : compactBase + EdgeDevices.Children.Count * slot, work.Height / scale);
        var width = (int)Math.Round(Width * scale);
        var height = (int)Math.Round(Height * scale);
        var x = horizontal ? anchor : settings.Side == DockSide.Left ? work.Left : work.Right - width;
        var y = horizontal ? settings.Side == DockSide.Top ? work.Top : work.Bottom - height : anchor;
        var current = Desktop.Bounds(this);
        if (current.Left != x || current.Top != y || current.Width != width || current.Height != height)
            Desktop.Place(this, x, y, width, height);
    }

    private void RenderEdgeContents(bool horizontal, DeviceRow[] rows, int extra)
    {
        var theme = model.Theme;
        theme.Apply(this);
        EdgeBall.Configure(theme, horizontal);
        Resources["HeadRadius"] = theme.Linked ? theme.TileRadius : new CornerRadius(13);
        Resources["HeadWidth"] = theme.Linked && horizontal ? 32d : 26d;
        Resources["HeadHeight"] = theme.Linked && !horizontal ? 32d : 26d;
        EdgeArrow.BorderBrush = theme.Linked ? Brushes.Transparent : theme.Rim;
        EdgeGrip.Child = theme.Grip(horizontal);
        Frame.Background = theme.Rail;
        Frame.BorderBrush = theme.Rim;
        EdgeStrip.Background = theme.Surface;
        var radius = Math.Min(14, theme.Radius);
        Frame.CornerRadius = settings.Side switch
        {
            DockSide.Left => new(0, radius, radius, 0),
            DockSide.Right => new(radius, 0, 0, radius),
            DockSide.Top => new(0, 0, radius, radius),
            _ => new(radius, radius, 0, 0)
        };
        var tileWidth = horizontal ? TileLength : TileThickness;
        var tileHeight = horizontal ? TileThickness : TileLength;
        EdgePanel.Margin = horizontal ? new Thickness(2, 1, 2, 1) : new Thickness(1, 2, 1, 2);
        EdgePanel.Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
        EdgeDevices.Orientation = EdgePanel.Orientation;
        EdgeSummary.Width = horizontal ? 14 : TileThickness;
        EdgeSummary.Height = horizontal ? TileThickness : 14;
        EdgeArrow.Width = tileWidth;
        EdgeArrow.Height = tileHeight;
        var gap = horizontal ? new Thickness(0, 0, 4, 0) : new Thickness(0, 0, 0, 4);
        EdgeDevices.Children.Clear();
        EdgeStrip.Children.Clear();
        var tileStyle = (Style)FindResource("EdgeDeviceButton");
        var inset = theme.Skin is DockSkin.Train or DockSkin.Caterpillar ? -2 : 0;
        var offset = horizontal ? new Thickness(0, inset, 0, -inset) : new Thickness(-inset, 0, inset, 0);
        foreach (var row in rows)
        {
            FrameworkElement label = settings.ShowEdgeIcons
                ? new System.Windows.Shapes.Path { Data = (Geometry)FindResource("PhoneGlyphGeometry"), Style = (Style)FindResource("ToolbarGlyph") }
                : new TextBlock { Text = row.EdgeLabel, FontFamily = theme.LabelFont,
                    FontSize = 15, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.NoWrap };
            System.Windows.Automation.AutomationProperties.SetAutomationId(label, settings.ShowEdgeIcons ? "EdgeDeviceIcon" : "EdgeDeviceLabel");
            var button = new Button
            {
                Style = tileStyle,
                Content = new Viewbox { Width = theme.Linked && !horizontal ? 17 : 22, Height = theme.Linked && horizontal ? 16 : 22,
                    Margin = offset, StretchDirection = StretchDirection.DownOnly, Child = label },
                Background = row.EdgeBackground, Foreground = theme.TileInk, BorderBrush = Brushes.Transparent,
                Width = tileWidth, Height = tileHeight, MinHeight = 0, Padding = new Thickness(0), Margin = gap, DataContext = row
            };
            if (host.HasPanel(row.Serial))
            {
                var content = (Viewbox)button.Content;
                button.Content = null;
                var tile = new Grid { Width = tileWidth - 2, Height = tileHeight - 2 };
                tile.Children.Add(content);
                var marker = new System.Windows.Shapes.Ellipse
                {
                    Fill = theme.Accent, Stroke = theme.Skin == DockSkin.Pixel ? theme.Surface : Brushes.White, StrokeThickness = 1,
                    Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top
                };
                System.Windows.Automation.AutomationProperties.SetAutomationId(marker, "OpenPanelMarker");
                tile.Children.Add(marker);
                button.Content = tile;
            }
            System.Windows.Automation.AutomationProperties.SetName(button, row.Tooltip);
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, "EdgeDevice:" + row.Serial);
            button.ToolTip = new ToolTip { Content = row.Tooltip, Placement = settings.Side switch { DockSide.Left => PlacementMode.Right, DockSide.Top => PlacementMode.Bottom, DockSide.Bottom => PlacementMode.Top, _ => PlacementMode.Left } };
            ToolTipService.SetInitialShowDelay(button, 0);
            ToolTipService.SetShowDuration(button, 20000);
            AttachEdgeDeviceGesture(button, row.Serial);
            EdgeDevices.Children.Add(button);
            EdgeStrip.Children.Add(new Border { Background = theme.ForDevice(row).Strip });
        }
        if (extra > 0 || rows.Length == 0)
        {
            var hidden = model.EdgeDevices.Skip(rows.Length).ToArray();
            var status = extra == 0 ? model.AdbAvailable ? theme.Offline : theme.Error
                : hidden.Any(d => d.NeedsAuthorization) ? theme.Unauthorized
                : hidden.Any(d => !d.IsOnline) ? theme.Offline : theme.Online;
            var button = new Button
            {
                Style = tileStyle,
                Content = extra > 0 ? "+" + extra : model.AdbAvailable ? "○" : "!",
                Width = tileWidth, Height = tileHeight, MinHeight = 0, Padding = new Thickness(0), Margin = gap, FontSize = 12,
                Background = status.Tile, Foreground = theme.TileInk, BorderBrush = Brushes.Transparent, FontWeight = FontWeights.SemiBold
            };
            button.Click += (_, _) => { host.ShowFromTray(); };
            button.ToolTip = extra > 0 ? $"其余 {extra} 台中 {hidden.Count(d => d.IsOnline)} 台在线，点击展开" : model.EmptyMessage;
            System.Windows.Automation.AutomationProperties.SetName(button, extra > 0 ? "展开其余设备" : model.EmptyTitle);
            EdgeDevices.Children.Add(button);
            EdgeStrip.Children.Add(new Border { Background = status.Strip });
        }
        EdgeStrip.Columns = horizontal ? EdgeStrip.Children.Count : 1;
        for (var i = 0; i < EdgeStrip.Children.Count; i++)
        {
            var segment = (Border)EdgeStrip.Children[i];
            segment.CornerRadius = new CornerRadius(4);
            if (i > 0) segment.Margin = horizontal ? new Thickness(4, 0, 0, 0) : new Thickness(0, 4, 0, 0);
        }
    }

    private void AttachEdgeDeviceGesture(Button button, string serial)
    {
        void OpenTarget()
        {
            if (!IsVisible || pressStart is not null || menuOpen || host.Exiting) return;
            var target = model.Devices.FirstOrDefault(row => row.Serial == serial);
            if (target is not null) host.OpenDevice(target);
        }

        NativePoint? pressedAt = null;
        button.Click += (_, _) => OpenTarget();
        button.PreviewMouseLeftButtonDown += (_, e) => pressedAt = EventPoint(e);
        button.LostMouseCapture += (_, _) => pressedAt = null;
        button.PreviewMouseMove += (_, e) =>
        {
            if (pressedAt is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
            var current = EventPoint(e);
            var left = start.X - current.X;
            if (left < 12 * Desktop.Scale(this) || left < Math.Abs(start.Y - current.Y)) return;
            pressedAt = null;
            button.ReleaseMouseCapture();
            OpenTarget();
        };
    }

    internal static FloatingTabPlacement FloatingTabAnchor(DockSide side, NativeRect work, NativeRect bounds) => side switch
    {
        DockSide.Left => new(side, work.Left, Math.Clamp(bounds.Top, work.Top, work.Bottom - 1)),
        DockSide.Right => new(side, work.Right - 1, Math.Clamp(bounds.Top, work.Top, work.Bottom - 1)),
        DockSide.Top => new(side, Math.Clamp(bounds.Left, work.Left, work.Right - 1), work.Top),
        _ => new(side, Math.Clamp(bounds.Left, work.Left, work.Right - 1), work.Bottom - 1)
    };

    private void RememberVisibleTab()
    {
        var bounds = Desktop.Bounds(this);
        settings.FloatingTab = new FloatingTabPlacement(settings.Side, bounds.Left, bounds.Top);
    }

    private NativePoint EventPoint(MouseEventArgs e)
    {
        var point = PointToScreen(e.GetPosition(this));
        return new NativePoint { X = (int)Math.Round(point.X), Y = (int)Math.Round(point.Y) };
    }
    private void SummaryMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || pressStart is not null) return;
        e.Handled = true;
        BeginSummaryPress(EventPoint(e));
    }
    private void BeginSummaryPress(NativePoint start)
    {
        edgeTimer.Stop();
        pressStart = start;
        pressBounds = Desktop.Bounds(this);
        draggingEdge = false;
        EdgeSummary.Focus();
        if (!EdgeSummary.CaptureMouse()) FinishPress(true);
    }
    private void SummaryMouseMove(object sender, MouseEventArgs e)
    {
        if (pressStart is not null && e.LeftButton == MouseButtonState.Pressed) UpdateSummaryDrag(EventPoint(e));
    }
    private void UpdateSummaryDrag(NativePoint cursor)
    {
        if (pressStart is not { } start) return;
        var dx = cursor.X - start.X; var dy = cursor.Y - start.Y;
        if (!draggingEdge)
        {
            var scale = Desktop.Scale(this);
            if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance * scale &&
                Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance * scale) return;
            draggingEdge = true;
            Opacity = .93;
            ToolTipService.SetIsEnabled(EdgePanel, false);
        }
        Desktop.Place(this, pressBounds.Left + dx, pressBounds.Top + dy);
    }
    private void SummaryMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || pressStart is null) return;
        e.Handled = true;
        FinishPress(false, EventPoint(e));
    }
    private void FinishPress(bool cancel, NativePoint? releasePoint = null)
    {
        if (pressStart is null) return;
        if (!cancel && releasePoint is { } release) UpdateSummaryDrag(release);
        pressStart = null;
        Opacity = 1;
        ToolTipService.SetIsEnabled(EdgePanel, true);
        var wasDragging = draggingEdge;
        draggingEdge = false;
        EdgeSummary.ReleaseMouseCapture();
        if (wasDragging && !cancel)
        {
            var cursor = releasePoint ?? Desktop.Cursor; var work = Desktop.WorkArea(cursor);
            MoveFloatingTab(Desktop.Nearest(cursor, work), work);
        }
        else
        {
            // Restore the saved anchor and apply any device changes deferred during capture.
            RenderEdge();
        }
        UpdateEdgeTimer();
    }
    private void SummaryLostCapture(object sender, MouseEventArgs e) { if (pressStart is not null) FinishPress(true); }
    private void SummaryKeyDown(object sender, KeyEventArgs e)
    {
        if (pressStart is not null) return;
        var side = e.Key switch { Key.Left => DockSide.Left, Key.Right => DockSide.Right, Key.Up => DockSide.Top, Key.Down => DockSide.Bottom, _ => DockSide.None };
        if (side == DockSide.None) return;
        e.Handled = true;
        if (side != settings.Side) MoveFloatingTab(side, Desktop.WorkArea(this));
    }
    private void MoveFloatingTab(DockSide side, NativeRect work)
    {
        settings.FloatingTab = FloatingTabAnchor(side, work, Desktop.Bounds(this));
        RenderEdge();
        RememberVisibleTab();
        host.SaveSettings();
    }
    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        keyboardNavigation = true;
        edgeTimer.Stop();
        if (edgeRetracted) { SetEdgeRetracted(false); EdgeSummary.Focus(); }
        if (e.Key == Key.Escape && pressStart is not null) { FinishPress(true); e.Handled = true; }
    }
}
