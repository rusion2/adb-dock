using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AdbDock.Core;

namespace AdbDock.App;

internal partial class DevicePanelWindow : Window
{
    private readonly MainWindow host;
    private readonly AppSettings settings;
    private readonly PanelPreferences preferences;
    private readonly DispatcherTimer leaveTimer = new();
    private bool dragging;
    internal bool ChoosingFile { get; set; }
    internal DeviceRow Row => (DeviceRow)DataContext;
    internal string Serial { get; }

    internal DevicePanelWindow(MainWindow host, DeviceRow row, AppSettings settings, PanelPreferences preferences)
    {
        this.host = host;
        this.settings = settings;
        this.preferences = preferences;
        Serial = row.Serial;
        InitializeComponent();
        Title = row.Name + " · " + Serial;
        Icon = host.Icon;
        DataContext = row;
        AutomationProperties.SetAutomationId(this, "DevicePanel:" + Serial);
        SourceInitialized += (_, _) =>
        {
            Desktop.ToolWindow(this);
            HwndSource.FromHwnd(Desktop.Handle(this))?.AddHook(DisplayChanged);
        };
        leaveTimer.Tick += (_, _) =>
        {
            leaveTimer.Stop();
            if (IsMouseOver || !IsVisible) return;
            if (ChoosingFile || dragging || IsMouseCaptureWithin || CaptureButton.ContextMenu?.IsOpen == true)
                ScheduleCollapse();
            else Close();
        };
        MouseEnter += (_, _) => leaveTimer.Stop();
        MouseLeave += (_, _) => ScheduleCollapse();
        Closed += (_, _) => leaveTimer.Stop();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        ApplyPreferences();
    }

    private nint DisplayChanged(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message is 0x02E0 or 0x007E || (message == 0x001A && wParam == 0x002F))
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (!dragging && IsVisible) Desktop.Clamp(this);
            });
        return 0;
    }

    internal void ScheduleCollapse()
    {
        leaveTimer.Stop();
        if (IsVisible && !IsMouseOver && AutoButton.IsChecked == true)
        {
            leaveTimer.Interval = TimeSpan.FromSeconds(settings.AutoCollapseDelaySeconds);
            leaveTimer.Start();
        }
    }

    internal void ApplyPreferences()
    {
        DockTheme.For(settings.Skin).Apply(this);
        Topmost = preferences.Topmost ?? settings.PanelTopmost;
        PinButton.IsChecked = Topmost;
        AutoButton.IsChecked = preferences.AutoCollapse ?? settings.PanelAutoCollapse;
        StyleToggle(PinButton, "此面板置顶");
        StyleToggle(AutoButton, "鼠标移开后自动收起此面板");
        ScheduleCollapse();
    }

    private void StyleToggle(ToggleButton button, string title)
    {
        var on = button.IsChecked == true;
        button.Background = on ? (Brush)FindResource("AccentTint") : Brushes.Transparent;
        button.Foreground = (Brush)FindResource(on ? "Accent" : "Muted");
        button.ToolTip = title + (on ? "（已开启）" : "（已关闭）");
    }

    private void PreferenceClick(object sender, RoutedEventArgs e)
    {
        if (sender == PinButton) preferences.Topmost = PinButton.IsChecked;
        else preferences.AutoCollapse = AutoButton.IsChecked;
        ApplyPreferences();
        host.SaveSettings();
    }

    internal void RememberPosition()
    {
        if (!settings.RememberPanels || !IsVisible) return;
        var bounds = Desktop.Bounds(this);
        preferences.X = bounds.Left;
        preferences.Y = bounds.Top;
    }

    private void DragPanel(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || MainWindow.IsControl(e.OriginalSource as DependencyObject)) return;
        dragging = true;
        try { DragMove(); }
        catch (InvalidOperationException) { return; }
        finally { dragging = false; }
        if (!IsVisible) return;
        Desktop.Clamp(this);
        RememberPosition();
        host.SaveSettings();
        ScheduleCollapse();
    }

    internal void Refresh(DeviceRow row, bool busy, MainWindow.ActivityHistory history)
    {
        if (row.Serial != Serial) throw new InvalidOperationException("设备面板不能切换序列号。");
        DataContext = row;
        Title = row.Name + " · " + Serial;
        Actions.IsEnabled = row.IsOnline;
        foreach (Button button in Actions.Children)
            button.IsEnabled = !busy || button.Tag is "commands" or "logcat";
        Feedback.Text = row.IsOnline ? history.Status : row.AuthorizationHint ?? "设备已离线，等待重新连接";
        Feedback.ToolTip = Feedback.Text;
        Feedback.Foreground = row.IsOnline ? row.Theme.Feedback(history.Tone) : row.Tone;
        ResultButton.IsEnabled = history.Results.Count != 0;
        LatestButton.Visibility = history.LatestFile is null ? Visibility.Collapsed : Visibility.Visible;
        LatestButton.Content = history.LatestFile is { } file && MainWindow.IsVideo(file) ? "打开视频" : "打开图片";
    }

    private async void ActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string action }) await host.RunDeviceActionAsync(Row, action);
    }
    private void ClosePanel(object sender, RoutedEventArgs e) => Close();
    private void AliasClick(object sender, RoutedEventArgs e) => host.EditAlias(Row);
    private void CopySerialClick(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(Serial); host.DeviceFeedback(Serial, "序列号已复制"); }
        catch (Exception ex) { host.DeviceFeedback(Serial, ex.Message, true); }
    }
    private void ResultsClick(object sender, RoutedEventArgs e) => host.ShowHistory(Serial);
    private void LatestClick(object sender, RoutedEventArgs e) => host.OpenLatest(Serial);
}
