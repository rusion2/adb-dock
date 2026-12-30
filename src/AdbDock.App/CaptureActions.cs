using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AdbDock.Core;

namespace AdbDock.App;

public partial class MainWindow
{
    private sealed class Recording
    {
        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public readonly TaskCompletionSource Stop = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Saving { get; set; }
    }

    private readonly Dictionary<string, Recording> recordings = new(StringComparer.Ordinal);
    private readonly DispatcherTimer recordingTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private bool IsCurrentTarget(DeviceRow row) => model.Devices.Any(d => d.IsOnline &&
        d.Serial == row.Serial && d.Device.TransportId == row.Device.TransportId);

    private void ShowCaptureMenu(DeviceRow row)
    {
        if (!panels.TryGetValue(row.Serial, out var panel)) return;
        if (recordings.TryGetValue(row.Serial, out var recording))
        {
            recording.Stop.TrySetResult();
            UpdateCaptureButtons();
            return;
        }
        var menu = new ContextMenu { PlacementTarget = panel.CaptureButton, Placement = PlacementMode.Bottom };
        panel.CaptureButton.ContextMenu = menu;
        menu.Closed += (_, _) => { panel.CaptureButton.ContextMenu = null; panel.ScheduleCollapse(); };
        void Add(string title, Func<DeviceRow, Task> action)
        {
            var item = new MenuItem { Header = title, Padding = new Thickness(10, 7, 14, 7) };
            item.Click += async (_, _) =>
            {
                if (IsCurrentTarget(row)) await action(row);
                else DeviceFeedback(row.Serial, "设备连接已变化，请重新选择设备。", true);
            };
            menu.Items.Add(item);
        }
        Add("直接截图", QuickScreenshotAsync);
        Add("截图另存为…", SaveScreenshotAsync);
        menu.Items.Add(new Separator());
        Add("开始录屏 · MP4（无声，最长 3 分钟）", StartRecordingAsync);
        menu.IsOpen = true;
    }

    private void UpdateCaptureButtons()
    {
        foreach (var panel in panels.Values) UpdateCaptureButton(panel);
    }

    private void UpdateCaptureButton(DevicePanelWindow panel)
    {
        var current = recordings.GetValueOrDefault(panel.Serial);
        panel.CameraGlyph.Visibility = current is null ? Visibility.Visible : Visibility.Collapsed;
        panel.StopGlyph.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;
        panel.CaptureButton.Foreground = current is null ? model.Theme.Ink : model.Theme.Error.Text;
        panel.CaptureButton.ToolTip = current is null ? "截图或录制屏幕" : "停止录屏并保存到 " + settings.ScreenshotDirectory;
        panel.CaptureLabel.Text = current is null ? "截图 / 录屏" : current.Saving ? "正在保存…" :
            current.Stop.Task.IsCompleted ? "正在停止…" : $"停止 {current.Clock.Elapsed:mm\\:ss}";
        if (current is not null) panel.CaptureButton.IsEnabled = !current.Saving && !current.Stop.Task.IsCompleted;
    }

    private async Task StartRecordingAsync(DeviceRow row)
    {
        if (operations is not { } service || !IsCurrentTarget(row)) return;
        var recording = new Recording();
        if (!recordings.TryAdd(row.Serial, recording)) return;
        recordingTimer.Start();
        UpdateCaptureButtons();
        try
        {
            var fileName = $"Recording-{DateTime.Now:yyyyMMdd-HHmmssfff}-{Guid.NewGuid().ToString("N")[..8]}.mp4";
            var path = Path.Combine(Path.GetFullPath(settings.ScreenshotDirectory), fileName);
            DeviceFeedback(row.Serial, "正在录屏，点击停止即可保存");
            var warning = await service.RecordScreenAsync(row.Serial, path, recording.Stop.Task, () =>
                Dispatcher.BeginInvoke(() => { recording.Saving = true; UpdateCaptureButtons(); }), lifetime.Token);
            DeviceFeedback(row.Serial, "录屏已保存" + (warning is null ? "" : "，清理提示见结果"), warning is not null);
            RecordResult(row.Name + " · 录屏", $"设备：{row.Serial}\n已保存到：{path}\n{warning}", path, row.Serial);
        }
        catch (OperationCanceledException)
        {
            DeviceFeedback(row.Serial, "录屏已中断", true);
            RecordResult(row.Name + " · 录屏", $"设备：{row.Serial}\n录屏已中断，设备临时文件可能保留在 /data/local/tmp。", serial: row.Serial);
        }
        catch (Exception ex) { ReportError(new IOException($"{row.Name} · 录屏失败\n{ex.Message}", ex), row.Serial); }
        finally
        {
            recordings.Remove(row.Serial);
            if (recordings.Count == 0) recordingTimer.Stop();
            UpdateView();
        }
    }
}
