using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AdbDock.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace AdbDock.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore store = new(Environment.GetEnvironmentVariable("ADBDOCK_HOME"));
    private readonly MainViewModel model = new();
    private readonly AppSettings settings;
    private readonly CancellationTokenSource lifetime = new();
    private readonly SemaphoreSlim restartGate = new(1, 1);
    private readonly HashSet<string> busy = new(StringComparer.Ordinal);
    private readonly HashSet<object> openMenus = new();
    private AdbService? adb;
    private AdbOperations? operations;
    private MirrorManager? mirrors;
    private Forms.NotifyIcon? tray;
    private System.Drawing.Icon? trayIcon;
    private int generation;
    private int interactionDepth;
    private bool exiting;
    private bool loaded;

    public MainWindow()
    {
        settings = store.Load();
        model.SetDeviceAliases(settings.DeviceAliases);
        SyncStartupState();
        InitializeComponent();
        ApplySkin();
        recordingTimer.Tick += (_, _) => UpdateCaptureButtons();
        Icon = AppIcon.CreateWindowIcon();
        Edge = new EdgeWindow(this, settings, model);
        DataContext = model;
        Topmost = settings.Topmost;
        InitializeInteraction();
        Loaded += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            RestorePlacement();
            CreateTray();
            await RestartServicesAsync();
            if (store.LoadError is not null) model.Feedback(store.LoadError, true);
        };
        Closing += ClosingWindow;
    }

    private void ApplySkin()
    {
        model.SetSkin(settings.Skin);
        model.Theme.Apply(this);
    }

    private void CreateTray()
    {
        trayIcon = AppIcon.CreateTrayIcon();
        tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "ADB Dock · 正在连接", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Opened += (_, _) => SetMenuInteraction(menu, true);
        menu.Closed += (_, _) => SetMenuInteraction(menu, false);
        menu.Items.Add("显示设备面板", null, (_, _) => Dispatcher.BeginInvoke(ShowFromTray));
        var collapseItem = menu.Items.Add("收起到屏幕边缘", null, (_, _) => Dispatcher.BeginInvoke(() => { Show(); CollapsePanel(); }));
        menu.Opening += (_, _) => collapseItem.Enabled = settings.ShowFloatingTab && IsVisible;
        menu.Items.Add("设置", null, (_, _) => Dispatcher.BeginInvoke(() => { ShowFromTray(); OpenSettings(this, new RoutedEventArgs()); }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 ADB Dock", null, (_, _) => Dispatcher.BeginInvoke(async () => await ExitAsync()));
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ShowFromTray);
    }

    private async Task RestartServicesAsync()
    {
        await restartGate.WaitAsync();
        try
        {
            var currentGeneration = ++generation;
            await StopServicesAsync();
            if (exiting) return;
            model.SetListenerWarning(null);
            model.Apply(new(Array.Empty<AdbDevice>(), "正在连接 ADB…"), MainViewModel.DiscoveryState.Connecting);
            model.Feedback("正在检查 ADB 连接…");
            UpdateView();
            string path;
            try { path = ToolResolver.Resolve(settings.AdbPath, "adb.exe"); }
            catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
            {
                model.Apply(new(Array.Empty<AdbDevice>(), ex.Message), MainViewModel.DiscoveryState.NeedsAdbSetup);
                if (string.IsNullOrWhiteSpace(settings.AdbPath)) model.Feedback("等待配置 ADB", Palette.Gray);
                else ReportError(ex);
                UpdateView();
                return;
            }
            operations = new AdbOperations(path);
            adb = new AdbService(path);
            adb.ListenerWarningChanged += warning => Dispatcher.BeginInvoke(() =>
            {
                if (currentGeneration == generation && !exiting) model.SetListenerWarning(warning);
            });
            adb.SnapshotChanged += snapshot => Dispatcher.BeginInvoke(() =>
            {
                if (currentGeneration != generation || exiting) return;
                operations?.ApplySnapshot(snapshot);
                mirrors?.ApplySnapshot(snapshot);
                model.Apply(snapshot);
                var firstConnection = snapshot.IsAvailable && snapshot.OnlineCount > 0 && !settings.HasConnectedDevice;
                if (firstConnection) settings.HasConnectedDevice = true;
                if (snapshot.Error is not null) model.Feedback(snapshot.Error, true);
                else if (!busy.Any() && recordings.Count == 0) model.Feedback("设备状态已同步 · " + model.Aggregate);
                if (tray is not null) tray.Text = $"ADB Dock · {model.OnlineCount}{model.TotalCount} · {model.Aggregate}";
                UpdateView();
                if (firstConnection) SaveSettings();
            });
            await adb.StartAsync(lifetime.Token);
        }
        catch (OperationCanceledException) when (exiting) { }
        catch (Exception ex) when (!exiting)
        {
            model.Apply(new(Array.Empty<AdbDevice>(), ex.Message));
            ReportError(ex);
            UpdateView();
        }
        finally { restartGate.Release(); }
    }

    private async Task StopServicesAsync()
    {
        var oldMirrors = mirrors; mirrors = null;
        var oldOperations = operations; operations = null;
        var oldAdb = adb; adb = null;
        if (oldMirrors is not null) await oldMirrors.DisposeAsync();
        if (oldOperations is not null) await oldOperations.DisposeAsync();
        if (oldAdb is not null) await oldAdb.DisposeAsync();
    }

    private void UpdateView()
    {
        if (exiting) return;
        EmptyPanel.Visibility = model.HasDevices ? Visibility.Collapsed : Visibility.Visible;
        ListLabel.Visibility = model.HasDevices ? Visibility.Visible : Visibility.Collapsed;
        RefreshPanels();
        var showTab = settings.ShowFloatingTab;
        FloatButton.IsChecked = showTab;
        FloatButton.Background = showTab ? (Brush)FindResource("AccentTint") : Brushes.Transparent;
        FloatButton.Foreground = (Brush)FindResource(showTab ? "Accent" : "Muted");
        FloatButton.BorderBrush = showTab ? FloatButton.Foreground : Brushes.Transparent;
        FloatButton.BorderThickness = new Thickness(showTab ? 1 : 0);
        FloatIndicator.Visibility = showTab ? Visibility.Visible : Visibility.Hidden;
        FloatButton.ToolTip = showTab ? "显示浮窗（已开启）" : "显示浮窗（已关闭）";
        CloseButton.ToolTip = showTab ? "关闭列表，保留贴边浮窗" : "关闭面板，保留托盘图标";
        TitleBar.ToolTip = showTab ? "拖向屏幕边缘并松开即可收起" : "拖动可移动面板";
        Edge.Refresh();
        UpdateLeaveTimer();
    }

    private void DeviceClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is DeviceRow row) OpenDevice(row);
    }
    private void EditAliasClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { CommandParameter: DeviceRow row }) EditAlias(row);
    }

    internal void EditAlias(DeviceRow row)
    {
        if (ActivateTool(row.Serial, "alias")) return;
        var dialog = new DeviceAliasWindow(row);
        dialog.Closed += (_, _) =>
        {
            if (!exiting && dialog.Accepted && row.Alias != dialog.Alias) SaveAlias(row, dialog.Alias);
        };
        ShowTool(dialog, row.Serial, "alias");
    }

    private void SaveAlias(DeviceRow row, string? newAlias)
    {
        var previous = settings.DeviceAliases;
        var aliases = new Dictionary<string, string>(previous, StringComparer.Ordinal);
        if (newAlias is { } alias) aliases[row.Serial] = alias;
        else aliases.Remove(row.Serial);
        settings.DeviceAliases = aliases;
        try { store.Save(settings); }
        catch (Exception ex)
        {
            settings.DeviceAliases = previous;
            ReportError(ex);
            return;
        }
        model.SetDeviceAliases(aliases);
        DeviceFeedback(row.Serial, newAlias is null ? "已清除设备备注" : "已保存设备备注 · " + newAlias);
        UpdateView();
    }
    private async void RefreshClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (adb is null) await RestartServicesAsync();
            else await adb.RefreshAsync(lifetime.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ReportError(ex); }
    }
    internal async Task RunDeviceActionAsync(DeviceRow row, string action)
    {
        if (!IsCurrentTarget(row) || operations is not { } service || exiting) return;
        if (ActivateTool(row.Serial, action)) return;
        if (action == "mirror")
        {
            await ExecuteAsync(row, "启动投屏", async token =>
            {
                if (mirrors is null)
                {
                    mirrors = new MirrorManager(ToolResolver.Resolve(settings.ScrcpyPath, "scrcpy.exe"), adb!.ExecutablePath);
                    mirrors.ApplySnapshot(new DeviceSnapshot(model.Devices.Select(row => row.Device).ToArray()));
                    var mirrorGeneration = generation;
                    mirrors.StatusChanged += (serial, text) => Dispatcher.BeginInvoke(() =>
                    {
                        if (exiting || generation != mirrorGeneration) return;
                        var failed = text.Contains("失败") || text.Contains("未能") || text.Contains("超时") || text.StartsWith("scrcpy 已退出", StringComparison.Ordinal);
                        DeviceFeedback(serial, text, failed);
                        RecordResult(serial + " · 投屏会话", text, serial: serial);
                    });
                }
                await mirrors.StartOrShowAsync(row.Serial, token);
            }, "投屏会话已启动；关闭 scrcpy 窗口可结束投屏");
        }
        else if (action == "screenshot")
        {
            ShowCaptureMenu(row);
        }
        else if (action == "install")
        {
            var picker = new OpenFileDialog { Title = "选择要安装到 " + row.Name + " 的 APK", Filter = "Android 安装包|*.apk", CheckFileExists = true, Multiselect = false };
            if (!panels.TryGetValue(row.Serial, out var panel)) return;
            panel.ChoosingFile = true;
            try { if (picker.ShowDialog(panel) != true) return; }
            finally { panel.ChoosingFile = false; panel.ScheduleCollapse(); }
            await ExecuteAsync(row, "安装 APK", token => service.InstallAsync(row.Serial, picker.FileName, token), "安装成功 · " + Path.GetFileName(picker.FileName));
        }
        else if (action == "info")
        {
            string? text = null;
            if (await ExecuteAsync(row, "读取设备信息", async token => text = await service.ReadInfoAsync(row.Serial, token), "设备信息读取完成", detail: () => text)
                && IsCurrentTarget(row) && service == operations && !exiting)
                ShowTool(new DeviceInfoWindow(row.Serial, service, text!), row.Serial, action);
        }
        else if (action == "commands")
        {
            ShowTool(new CommandsWindow(row, store, settings, async (command, token) =>
            {
                if (operations is not { } current || !model.Devices.Any(d => d.Serial == row.Serial && d.IsOnline))
                    throw new InvalidOperationException("设备已离线，请等待重新连接。");
                var result = await current.RunCommandAsync(row.Serial, command, token);
                var summary = $"设备：{row.Serial}\n退出码：{result.ExitCode}";
                RecordResult(row.Name + " · ADB 命令", summary, serial: row.Serial);
                return result;
            }), row.Serial, action);
        }
        else if (action == "logcat") ShowTool(new LogWindow(row.Serial, service), row.Serial, action);
    }

    private async Task<bool> ExecuteAsync(DeviceRow device, string label, Func<CancellationToken, Task> action, string success,
        Func<string?>? detail = null, string? filePath = null)
    {
        var currentDevice = model.Devices.FirstOrDefault(d => d.Serial == device.Serial && d.IsOnline);
        if (currentDevice is null || currentDevice.Device.TransportId != device.Device.TransportId)
        {
            var message = currentDevice is null ? "设备已断开或不可用，本次操作未开始。" : "设备连接已变化，请重新操作。";
            DeviceFeedback(device.Serial, message, true);
            RecordResult(device.Name + " · " + label, $"设备：{device.Serial}\n{message}", serial: device.Serial);
            return false;
        }
        if (!busy.Add(device.Serial))
        {
            DeviceFeedback(device.Serial, "正在执行其他操作，请稍后重试", true);
            return false;
        }
        DeviceFeedback(device.Serial, label + "…");
        UpdateView();
        try
        {
            await action(lifetime.Token);
            DeviceFeedback(device.Serial, success);
            RecordResult(device.Name + " · " + label, $"设备：{device.Serial}\n{detail?.Invoke() ?? success}", filePath, device.Serial);
            return true;
        }
        catch (OperationCanceledException)
        {
            DeviceFeedback(device.Serial, "操作已取消或设备已断开", true);
            RecordResult(device.Name + " · " + label, $"设备：{device.Serial}\n操作已取消或设备已断开。", serial: device.Serial);
            return false;
        }
        catch (Exception ex)
        {
            ReportError(new InvalidOperationException($"{device.Name} · {label}\n设备：{device.Serial}\n{ex.Message}", ex), device.Serial);
            return false;
        }
        finally { busy.Remove(device.Serial); UpdateView(); }
    }

    internal void OpenSettings(object sender, RoutedEventArgs e) => ShowSettings();

    private void ShowSettings(bool focusAdb = false)
    {
        if (ActivateTool("", "settings")) return;
        SyncStartupState();
        var dialog = new SettingsWindow(settings, store.DirectoryPath, focusAdb);
        var previousFocus = Keyboard.FocusedElement;
        outsideSince = null;
        dialog.Closed += async (_, _) =>
        {
            outsideSince = null;
            if (exiting) return;
            if (IsVisible && !Application.Current.Windows.OfType<Window>().Any(w => w != this && w != dialog && w.IsActive))
            {
                Activate();
                if (previousFocus is UIElement element && element.IsVisible && element.IsEnabled && element.Focusable)
                    Keyboard.Focus(element);
            }
            if (dialog.Accepted) await ApplySettingsAsync(dialog.Value);
        };
        ShowTool(dialog, action: "settings");
    }

    private async Task ApplySettingsAsync(AppSettings value)
    {
        try
        {
            if (value.AutoStart != settings.AutoStart) Desktop.ConfigureStartup(value.AutoStart);
            var toolsChanged = settings.AdbPath != value.AdbPath || settings.ScrcpyPath != value.ScrcpyPath;
            settings.AdbPath = value.AdbPath;
            settings.ScrcpyPath = value.ScrcpyPath;
            settings.ScreenshotDirectory = value.ScreenshotDirectory;
            settings.Topmost = value.Topmost;
            settings.AutoHideEdge = value.AutoHideEdge;
            settings.ShowEdgeIcons = value.ShowEdgeIcons;
            settings.Skin = value.Skin;
            settings.PanelTopmost = value.PanelTopmost;
            settings.PanelAutoCollapse = value.PanelAutoCollapse;
            settings.RememberPanels = value.RememberPanels;
            settings.ArrangePanels = value.ArrangePanels;
            settings.KeepOfflinePanels = value.KeepOfflinePanels;
            settings.AutoCollapse = value.AutoCollapse;
            settings.AutoCollapseDelaySeconds = value.AutoCollapseDelaySeconds;
            SyncStartupState();
            Topmost = value.Topmost;
            ApplySkin();
            foreach (var panel in panels.Values) panel.ApplyPreferences();
            outsideSince = null;
            UpdateView();
            SaveSettings();
            if (toolsChanged || !model.AdbAvailable) await RestartServicesAsync();
        }
        catch (Exception ex) { ReportError(ex); }
    }
    private void SyncStartupState()
    {
        try { settings.AutoStart = Desktop.IsStartupEnabled(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            settings.AutoStart = false;
            store.Log("无法读取登录自动启动状态：" + ex.Message);
        }
    }
    private void EmptyHelpClick(object sender, RoutedEventArgs e)
    {
        if (!model.AdbAvailable) ShowSettings(focusAdb: true);
        else ShowText("连接 Android 设备", "1. 在手机的开发者选项中开启 USB 调试。\n2. 使用支持数据传输的 USB 线连接电脑，并解锁手机。\n3. 在手机上允许此电脑进行 USB 调试。设备列表会自动更新。\n\n使用无线调试时，请先通过 ADB 建立连接。");
    }
    private static void FitDialog(Window dialog, NativeRect work, double scale)
    {
        var width = Math.Max(1, work.Width / scale - 16);
        var height = Math.Max(1, work.Height / scale - 16);
        dialog.MinWidth = Math.Min(dialog.MinWidth, width);
        dialog.MinHeight = Math.Min(dialog.MinHeight, height);
        dialog.MaxWidth = width;
        dialog.MaxHeight = height;
        if (!double.IsNaN(dialog.Width)) dialog.Width = Math.Min(dialog.Width, width);
        if (!double.IsNaN(dialog.Height)) dialog.Height = Math.Min(dialog.Height, height);
    }
    private void ContextMenuOpened(object sender, RoutedEventArgs e) => SetMenuInteraction(sender, true);
    private void ContextMenuClosed(object sender, RoutedEventArgs e) => SetMenuInteraction(sender, false);
    private void SetMenuInteraction(object menu, bool isOpen)
    {
        if (isOpen)
        {
            if (!openMenus.Add(menu)) return;
            outsideSince = null;
            interactionDepth++;
        }
        else
        {
            if (!openMenus.Remove(menu)) return;
            interactionDepth--;
        }
    }
    private void ShowText(string title, string text) => ShowTool(new TextWindow(title, text));
    public void ReportError(Exception ex, string? serial = null)
    {
        store.Log(ex.ToString());
        if (serial is null) model.Feedback(ex.Message, true);
        else DeviceFeedback(serial, ex.Message, true);
        RecordResult("操作失败", ex.Message, serial: serial);
    }
    internal void SaveSettings()
    {
        try
        {
            if (IsLoaded && IsVisible)
            {
                var rect = Desktop.Bounds(this);
                settings.WindowX = rect.Left; settings.WindowY = rect.Top;
            }
            store.Save(settings);
        }
        catch (Exception ex) { ReportError(ex); }
    }
    public void ShowFromTray()
    {
        if (exiting) return;
        ExpandPanel(true);
        Desktop.Clamp(this);
    }
    private void ClosingWindow(object? sender, CancelEventArgs e)
    {
        if (exiting) return;
        e.Cancel = true;
        if (interactionDepth > 0 || titleDragging) return;
        if (settings.ShowFloatingTab) CollapsePanel();
        else { SaveSettings(); Hide(); }
    }
    private async void ExitClick(object sender, RoutedEventArgs e) => await ExitAsync();
    internal async Task ExitAsync()
    {
        if (exiting) return;
        exiting = true;
        UpdateLeaveTimer();
        Edge.Refresh();
        foreach (var panel in panels.Values) panel.RememberPosition();
        SaveSettings();
        lifetime.Cancel();
        await restartGate.WaitAsync();
        try { await StopServicesAsync(); }
        catch (Exception ex) { store.Log(ex.ToString()); }
        finally { restartGate.Release(); }
        if (tray is not null) { tray.Visible = false; tray.Dispose(); }
        trayIcon?.Dispose();
        trayIcon = null;
        lifetime.Dispose();
        Application.Current.Shutdown();
    }
}
