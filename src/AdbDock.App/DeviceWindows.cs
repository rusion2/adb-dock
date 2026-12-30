using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using AdbDock.Core;

namespace AdbDock.App;

public partial class MainWindow
{
    internal EdgeWindow Edge { get; }
    internal bool Exiting => exiting;
    private readonly Dictionary<string, DevicePanelWindow> panels = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Serial, string Action), Window> tools = new();

    internal bool HasPanel(string serial) => panels.ContainsKey(serial);

    internal void OpenDevice(DeviceRow row)
    {
        if (exiting) return;
        if (panels.TryGetValue(row.Serial, out var existing))
        {
            ActivateWindow(existing);
            existing.ScheduleCollapse();
            return;
        }
        if (!row.IsOnline)
        {
            ShowText("设备需要处理", (row.AuthorizationHint ?? "请检查连接线、USB 调试和设备状态。") +
                $"\n\n{row.Status} · {row.Serial}");
            return;
        }
        if (!settings.Panels.TryGetValue(row.Serial, out var preferences) || preferences is null)
            settings.Panels[row.Serial] = preferences = new PanelPreferences();
        var panel = new DevicePanelWindow(this, row, settings, preferences);
        panels.Add(row.Serial, panel);
        panel.Closing += (_, _) => panel.RememberPosition();
        panel.Closed += (_, _) =>
        {
            panels.Remove(row.Serial);
            if (exiting) return;
            Edge.Refresh();
            SaveSettings();
        };
        RefreshPanel(panel, row);
        panel.Show();
        PlaceWindow(panel, settings.RememberPanels ? preferences : null);
        panel.ScheduleCollapse();
        Edge.Refresh();
    }

    private void RefreshPanels()
    {
        foreach (var panel in panels.Values.ToArray())
        {
            var current = model.Devices.FirstOrDefault(d => d.Serial == panel.Serial);
            if (current?.IsOnline != true && !settings.KeepOfflinePanels && model.AdbAvailable)
            {
                panel.Close();
                continue;
            }
            var row = current ?? new DeviceRow(panel.Row.Device with { State = "offline" }, panel.Row.Alias) { Theme = model.Theme };
            var history = History(panel.Serial);
            if (row.IsOnline && !panel.Row.IsOnline)
            {
                history.Status = "设备已重新连接";
                history.Tone = Palette.Green;
            }
            RefreshPanel(panel, row);
        }
    }

    private void RefreshPanel(DevicePanelWindow panel, DeviceRow row)
    {
        panel.Refresh(row, busy.Contains(row.Serial), History(row.Serial));
        UpdateCaptureButton(panel);
    }

    private static void ActivateWindow(Window window)
    {
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (!window.IsVisible) window.Show();
        window.Activate();
        Desktop.Clamp(window);
    }

    private bool ActivateTool(string serial, string action)
    {
        if (!tools.TryGetValue((serial, action), out var tool)) return false;
        ActivateWindow(tool);
        return true;
    }

    private void ShowTool(Window window, string serial = "", string action = "")
    {
        if (exiting) return;
        if (action.Length > 0)
        {
            if (ActivateTool(serial, action)) return;
            tools[(serial, action)] = window;
            window.Closed += (_, _) => tools.Remove((serial, action));
        }
        var anchor = panels.TryGetValue(serial, out var panel) ? (Window)panel : IsVisible ? this : Edge;
        window.Icon = Icon;
        window.Topmost = anchor.Topmost;
        if (serial.Length > 0 && !window.Title.EndsWith(" · " + serial, StringComparison.Ordinal)) window.Title += " · " + serial;
        FitDialog(window, Desktop.WorkArea(anchor), Desktop.Scale(anchor));
        window.Show();
        PlaceWindow(window, null, anchor);
        if (!window.IsKeyboardFocusWithin) window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    // Work in physical pixels so that a saved position survives mixed-DPI desktops.
    private void PlaceWindow(Window window, PanelPreferences? saved, Window? anchor = null)
    {
        var tab = Edge.IsVisible ? Desktop.Bounds(Edge) : Desktop.Bounds(this);
        var target = saved is { X: int x, Y: int y } ? new NativePoint { X = x, Y = y } :
            anchor is not null ? new NativePoint { X = Desktop.Bounds(anchor).Left, Y = Desktop.Bounds(anchor).Top } :
            new NativePoint { X = tab.Left, Y = tab.Top };
        var work = Desktop.WorkArea(target);
        Desktop.Place(window, target.X, target.Y);
        var scale = Desktop.Scale(window);
        var gap = (int)Math.Round(10 * scale);
        // Reserve space for the full tab even when it is currently a slim strip.
        if (Edge.IsVisible && Desktop.WorkArea(Edge).Equals(work))
        {
            var inset = (int)Math.Round(30 * Desktop.Scale(Edge)) + gap;
            switch (settings.Side)
            {
                case DockSide.Left: work.Left += inset; break;
                case DockSide.Right: work.Right -= inset; break;
                case DockSide.Top: work.Top += inset; break;
                case DockSide.Bottom: work.Bottom -= inset; break;
            }
        }
        var bounds = Desktop.Bounds(window);
        var width = Math.Min(work.Width, bounds.Width);
        var height = Math.Min(work.Height, bounds.Height);
        var maxX = work.Right - width;
        var maxY = work.Bottom - height;
        var left = settings.Side == DockSide.Left ? work.Left : settings.Side == DockSide.Right ? maxX : tab.Left;
        var top = settings.Side == DockSide.Top ? work.Top : settings.Side == DockSide.Bottom ? maxY : tab.Top;
        if (anchor is not null)
        {
            var parent = Desktop.Bounds(anchor);
            left = parent.Left - width - gap;
            top = parent.Top;
        }
        left = Math.Clamp(saved?.X ?? left, work.Left, maxX);
        top = Math.Clamp(saved?.Y ?? top, work.Top, maxY);
        if (settings.ArrangePanels && saved?.X is null)
        {
            var others = Application.Current.Windows.Cast<Window>()
                .Where(w => w != window && w != Edge && w.IsVisible && w.WindowState != WindowState.Minimized)
                .Select(Desktop.Bounds).Where(b => b.Right > work.Left && b.Left < work.Right && b.Bottom > work.Top && b.Top < work.Bottom).ToArray();
            var xs = others.SelectMany(b => new[] { b.Left - width - gap, b.Right + gap }).Append(left).Append(work.Left).Append(maxX);
            var ys = others.SelectMany(b => new[] { b.Top - height - gap, b.Bottom + gap }).Append(top).Append(work.Top).Append(maxY);
            var candidates = from cx in xs.Distinct() where cx >= work.Left && cx <= maxX
                             from cy in ys.Distinct() where cy >= work.Top && cy <= maxY
                             where !others.Any(b => cx < b.Right && cx + width > b.Left && cy < b.Bottom && cy + height > b.Top)
                             orderby Math.Abs(cx - left) + Math.Abs(cy - top)
                             select (NativePoint?)new NativePoint { X = cx, Y = cy };
            if (candidates.FirstOrDefault() is { } free)
            {
                left = free.X;
                top = free.Y;
            }
            else
            {
                var offset = (others.Length % 7 + 1) * gap * 3;
                left = Math.Clamp(left + (left > work.Left + work.Width / 2 ? -offset : offset), work.Left, maxX);
                top = Math.Clamp(top + (top > work.Top + work.Height / 2 ? -offset : offset), work.Top, maxY);
            }
        }
        Desktop.Place(window, left, top, width, height);
    }
}
