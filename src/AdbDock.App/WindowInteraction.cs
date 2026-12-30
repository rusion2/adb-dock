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

public partial class MainWindow
{
    private readonly DispatcherTimer leaveTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private long? outsideSince;
    private bool titleDragging;
    private bool titleDragCanceled;

    private void InitializeInteraction()
    {
        leaveTimer.Tick += (_, _) => EvaluateAutoCollapse(Desktop.Cursor, Environment.TickCount64);
        IsVisibleChanged += (_, _) => UpdateLeaveTimer();
        MouseEnter += (_, _) => outsideSince = null;
        SourceInitialized += (_, _) =>
        {
            Desktop.ToolWindow(this);
            HwndSource.FromHwnd(Desktop.Handle(this))?.AddHook(WindowMessage);
        };
    }

    private void UpdateLeaveTimer()
    {
        leaveTimer.IsEnabled = loaded && IsVisible && !exiting && settings.ShowFloatingTab
            && settings.AutoCollapse && settings.HasConnectedDevice;
        if (!leaveTimer.IsEnabled) outsideSince = null;
    }

    private void EvaluateAutoCollapse(NativePoint cursor, long nowMs)
    {
        if (!leaveTimer.IsEnabled || interactionDepth > 0 || titleDragging || tools.ContainsKey(("", "settings")) ||
            Desktop.Bounds(this).Contains(cursor) || (Edge.IsVisible && Desktop.Bounds(Edge).Contains(cursor)))
        {
            outsideSince = null;
            return;
        }
        outsideSince ??= nowMs;
        if (nowMs - outsideSince.Value >= settings.AutoCollapseDelaySeconds * 1000L) CollapsePanel();
    }

    private nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (titleDragging && message == 0x0100 && wParam == 0x1B)
            titleDragCanceled = true;
        if ((message is 0x02E0 or 0x007E || (message == 0x001A && wParam == 0x002F)) && loaded && !exiting)
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (titleDragging || exiting) return;
                FitExpanded();
                Desktop.Clamp(this);
            });
        return 0;
    }

    private void RestorePlacement()
    {
        FitExpanded();
        var work = settings.FloatingTab is { } tab ? Desktop.WorkArea(new NativePoint { X = tab.X, Y = tab.Y })
            : Desktop.WorkArea(this);
        var bounds = Desktop.Bounds(this);
        Desktop.Place(this, settings.WindowX ?? work.Right - bounds.Width - 32, settings.WindowY ?? work.Top + Math.Max(20, (work.Height - bounds.Height) / 2));
        FitExpanded();
        Desktop.Clamp(this);
        UpdateView();
    }
    private bool FitExpanded()
    {
        var scale = Desktop.Scale(this);
        var work = Desktop.WorkArea(this);
        var width = Math.Max(240, Math.Min(380, work.Width / scale - 16));
        var height = Math.Max(240, Math.Min(552, work.Height / scale - 16));
        if (Width == width && Height == height) return false;
        Width = width;
        Height = height;
        return true;
    }

    private void CollapsePanel() => CollapsePanelAt(null);

    private void CollapsePanelAt(FloatingTabPlacement? move)
    {
        if (interactionDepth > 0 || titleDragging || !IsVisible || !settings.ShowFloatingTab) return;
        if (move is not null) Edge.DockAt(move);
        SaveSettings();
        Hide();
    }

    private void ExpandPanel(bool focus)
    {
        outsideSince = null;
        if (!IsVisible)
        {
            Show();
            FitExpanded();
            PlaceWindow(this, null);
        }
        UpdateView();
        if (focus) { Activate(); CloseButton.Focus(); }
    }

    private void ClosePanelClick(object sender, RoutedEventArgs e) => Close();

    private void FloatingTabChanged(object sender, RoutedEventArgs e)
    {
        var enabled = FloatButton.IsChecked == true;
        if (settings.ShowFloatingTab == enabled) return;
        settings.ShowFloatingTab = enabled;
        outsideSince = null;
        UpdateView();
        SaveSettings();
        model.Feedback(enabled ? "已开启贴边浮窗" : "已关闭浮窗，可从托盘重新打开面板");
    }
    private void EdgeArrowClick(object sender, RoutedEventArgs e) { ExpandPanel(true); }

    internal static bool IsControl(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase) return true;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
    private void TitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed || IsControl(e.OriginalSource as DependencyObject)) return;
        var original = Desktop.Bounds(this);
        outsideSince = null;
        titleDragCanceled = false;
        titleDragging = true;
        try { DragMove(); }
        catch (InvalidOperationException) { titleDragCanceled = true; }
        finally { titleDragging = false; }
        if (titleDragCanceled || Mouse.LeftButton == MouseButtonState.Pressed)
        {
            Desktop.Place(this, original.Left, original.Top, original.Width, original.Height);
            Desktop.Clamp(this);
            return;
        }
        var current = Desktop.Bounds(this);
        var moved = Math.Max(Math.Abs(current.Left - original.Left), Math.Abs(current.Top - original.Top));
        // Clicking an already expanded card near its old edge must keep it open.
        if (moved < 3 * Desktop.Scale(this)) return;
        FinishTitleDrag(original);
    }

    private void FinishTitleDrag(NativeRect original)
    {
        if (interactionDepth > 0 || !IsVisible) return;
        outsideSince = null;
        var bounds = Desktop.Bounds(this);
        var work = Desktop.WorkArea(this);
        var scale = Desktop.Scale(this);
        var edges = new[]
        {
            (Side: DockSide.Left, Gap: bounds.Left - work.Left, Toward: original.Left - bounds.Left),
            (Side: DockSide.Right, Gap: work.Right - bounds.Right, Toward: bounds.Right - original.Right),
            (Side: DockSide.Top, Gap: bounds.Top - work.Top, Toward: original.Top - bounds.Top),
            (Side: DockSide.Bottom, Gap: work.Bottom - bounds.Bottom, Toward: bounds.Bottom - original.Bottom)
        };
        var edge = edges.Where(edge => edge.Gap <= 20 * scale && edge.Toward >= 3 * scale)
            .OrderBy(edge => edge.Gap).Select(edge => edge.Side).FirstOrDefault();
        Desktop.Clamp(this);
        if (edge != DockSide.None && settings.ShowFloatingTab)
            CollapsePanelAt(EdgeWindow.FloatingTabAnchor(edge, work, Desktop.Bounds(this)));
        else SaveSettings();
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        outsideSince = null;
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
    }
}
