using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace AdbDock.App;

public partial class MainWindow
{
    internal sealed class ActivityHistory
    {
        internal List<OperationResult> Results { get; } = new();
        internal string Status { get; set; } = "设备已连接";
        internal System.Windows.Media.Brush Tone { get; set; } = Palette.Gray;
        internal string? LatestFile { get; set; }
    }

    private readonly Dictionary<string, ActivityHistory> histories = new(StringComparer.Ordinal);
    private ActivityHistory History(string serial)
    {
        if (!histories.TryGetValue(serial, out var history)) histories.Add(serial, history = new());
        return history;
    }

    internal void DeviceFeedback(string serial, string status, bool failed = false)
    {
        var history = History(serial);
        history.Status = status;
        history.Tone = failed ? Palette.Red : Palette.Green;
        model.Feedback(serial + " · " + status, failed);
        if (panels.TryGetValue(serial, out var panel)) RefreshPanel(panel, panel.Row);
    }

    internal sealed record OperationResult(DateTime Time, string Title, string Detail);
    private readonly List<OperationResult> results = new();
    private string? latestScreenshot;

    private void RecordResult(string title, string detail, string? filePath = null, string? serial = null)
    {
        var result = new OperationResult(DateTime.Now, title, detail);
        if (serial is not null)
        {
            var history = History(serial);
            history.Results.Add(result);
            if (history.Results.Count > 20) history.Results.RemoveAt(0);
            if (filePath is not null) history.LatestFile = filePath;
            if (panels.TryGetValue(serial, out var panel)) RefreshPanel(panel, panel.Row);
        }
        results.Add(result);
        if (results.Count > 20) results.RemoveAt(0);
        ResultButton.IsEnabled = true;
        if (filePath is not null)
        {
            latestScreenshot = filePath;
            var video = IsVideo(filePath);
            OpenLatestScreenshotButton.Content = video ? "打开视频" : "打开图片";
            OpenLatestScreenshotButton.ToolTip = video ? "打开最近保存的录屏" : "打开最近保存的截图";
            OpenLatestScreenshotButton.Visibility = Visibility.Visible;
        }
    }

    internal static bool IsVideo(string path) => Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase);

    private void ResultsClick(object sender, RoutedEventArgs e) => ShowHistory(null);

    internal void ShowHistory(string? serial)
    {
        var history = serial is null ? null : History(serial);
        var entries = history?.Results ?? results;
        if (entries.Count == 0) return;
        var text = string.Join("\n\n────────────────────────\n\n", entries.AsEnumerable().Reverse()
            .Select(result => $"{result.Time:yyyy-MM-dd HH:mm:ss} · {result.Title}\n{result.Detail}"));
        ShowTool(new ResultsWindow(text, history is null ? latestScreenshot : history.LatestFile), serial ?? "");
    }

    private void OpenLatestScreenshotClick(object sender, RoutedEventArgs e) => OpenLatest(null);

    internal void OpenLatest(string? serial)
    {
        if ((serial is null ? latestScreenshot : History(serial).LatestFile) is not { } path) return;
        try { ResultsWindow.OpenScreenshot(path); }
        catch (Exception ex) { ReportError(ex, serial); }
    }
    private async void QuickScreenshotClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (((FrameworkElement)sender).DataContext is DeviceRow { IsOnline: true } row)
            await QuickScreenshotAsync(row);
    }

    private async System.Threading.Tasks.Task QuickScreenshotAsync(DeviceRow row)
    {
        string path;
        try
        {
            var fileName = $"Screenshot-{DateTime.Now:yyyyMMdd-HHmmssfff}-{Guid.NewGuid().ToString("N")[..8]}.png";
            path = Path.Combine(Path.GetFullPath(settings.ScreenshotDirectory), fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            ReportError(new IOException("无法使用截图目录：" + settings.ScreenshotDirectory, ex), row.Serial);
            return;
        }
        await CaptureScreenshotAsync(row, path);
    }

    private async System.Threading.Tasks.Task SaveScreenshotAsync(DeviceRow row)
    {
        if (operations is null) return;
        if (!panels.TryGetValue(row.Serial, out var panel)) return;
        var picker = CreateScreenshotPicker(row);
        panel.ChoosingFile = true;
        bool? accepted;
        try { accepted = picker.ShowDialog(panel); }
        finally { panel.ChoosingFile = false; panel.ScheduleCollapse(); }
        if (accepted == true) await CaptureScreenshotAsync(row, picker.FileName);
    }

    private async System.Threading.Tasks.Task CaptureScreenshotAsync(DeviceRow row, string path)
    {
        if (operations is not { } service) return;
        await ExecuteAsync(row, "截图", token => service.ScreenshotAsync(row.Serial, path, token),
            "截图已保存", detail: () => "已保存到：" + path, filePath: path);
    }

    private Microsoft.Win32.SaveFileDialog CreateScreenshotPicker(DeviceRow row)
    {
        var picker = new Microsoft.Win32.SaveFileDialog
        {
            Title = "保存 " + row.Name + " 的截图", Filter = "PNG 图片|*.png",
            FileName = $"Screenshot-{DateTime.Now:yyyyMMdd-HHmmss}.png",
            AddExtension = true, OverwritePrompt = true
        };
        try
        {
            picker.InitialDirectory = Directory.CreateDirectory(settings.ScreenshotDirectory).FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            ShowTool(new TextWindow("截图目录不可用", settings.ScreenshotDirectory + "\n" + ex.Message
                + "\n\n关闭此提示后，可在保存窗口中选择其他目录。"));
        }
        return picker;
    }
}

public sealed class ResultsWindow : TextWindow
{
    public ResultsWindow(string text, string? screenshot) : base("最近的操作结果", text)
    {
        Status.Text = "仅在本次运行中保留最近 20 条结果。";
        if (screenshot is null) return;
        var open = new Button { Content = MainWindow.IsVideo(screenshot) ? "打开最近录屏" : "打开最近截图", Margin = new Thickness(0, 0, 8, 0) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(open, "OpenScreenshotButton");
        open.Click += (_, _) =>
        {
            try
            {
                OpenScreenshot(screenshot);
            }
            catch (Exception ex) { Status.Text = "无法打开文件：" + ex.Message; }
        };
        Buttons.Children.Insert(0, open);
    }

    internal static void OpenScreenshot(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("文件已移动或删除。", path);
        if (!MainWindow.IsVideo(path) && !Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("只能打开 PNG 图片或 MP4 视频。");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
