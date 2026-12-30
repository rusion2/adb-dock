using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using AdbDock.Core;
using Microsoft.Win32;

namespace AdbDock.App;

public partial class CommandsWindow : Window
{
    private readonly string path;
    private readonly SettingsStore store;
    private readonly AppSettings settings;
    private readonly ObservableCollection<CommandPreset> presets;
    private readonly Func<string, CancellationToken, Task<ProcessResult>> run;
    private List<AdbCommand> commands = [];
    private CancellationTokenSource? pending;

    public CommandsWindow(DeviceRow device, SettingsStore store, AppSettings settings, Func<string, CancellationToken, Task<ProcessResult>> run)
    {
        InitializeComponent();
        this.run = run;
        this.store = store;
        this.settings = settings;
        DeviceText.Text = $"{device.Name}  ·  {device.Serial}";
        DeviceText.ToolTip = DeviceText.Text;
        path = Path.Combine(store.DirectoryPath, "commands.json");
        presets = new(AdbCommand.Presets.OrderBy(item =>
        {
            var index = settings.RecentPresetNames.IndexOf(item.Name);
            return index < 0 ? int.MaxValue : index;
        }));
        Presets.ItemsSource = presets;
        CategoryInput.ItemsSource = AdbCommand.Presets.Select(p => p.Category).Distinct().Prepend("全部分类").ToArray();
        CategoryInput.SelectionChanged += (_, _) => FilterPresets();
        SearchInput.TextChanged += (_, _) => FilterPresets();
        PackageInput.TextChanged += (_, _) =>
        {
            PackageHint.Visibility = PackageInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (Presets.SelectedItem is CommandPreset { NeedsPackage: true } preset)
                CommandInput.Text = preset.Resolve(PackageInput.Text) ?? preset.Command;
        };
        CategoryInput.SelectedIndex = 0;
        CommandInput.TextChanged += (_, _) => { Output.Clear(); CopyButton.IsEnabled = false; };
        try { Refresh(ReadLibrary()); }
        catch (Exception ex)
        {
            SaveButton.IsEnabled = ImportButton.IsEnabled = ExportButton.IsEnabled = false;
            Notify($"请检查 {path}，已暂停写入。{ex.Message}", true);
        }
        Activated += (_, _) => SyncLibrary();
        Closed += (_, _) => pending?.Cancel();
    }

    private List<AdbCommand> ReadLibrary() => File.Exists(path) ? CommandLibrary.Read(path) : [];

    // Keep edits intact if another device window changes the shared library.
    private void SyncLibrary()
    {
        if (pending != null || !SaveButton.IsEnabled) return;
        var selected = Custom.SelectedItem as AdbCommand;
        if (selected != null && (NameInput.Text != selected.Name || CommandInput.Text != selected.Command)) return;
        try
        {
            var latest = ReadLibrary();
            if (latest.SequenceEqual(commands)) return;
            Refresh(latest);
            if (selected != null)
                Custom.SelectedIndex = commands.FindIndex(item => item.Name == selected.Name);
        }
        catch (Exception ex) { Notify(ex.Message, true); }
    }

    private void FilterPresets()
    {
        var category = CategoryInput.SelectedIndex > 0 ? CategoryInput.SelectedItem as string : null;
        var query = SearchInput.Text.Trim();
        Presets.Items.Filter = item => item is CommandPreset preset &&
            (category is null || category == preset.Category) &&
            (preset.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             preset.Command.Contains(query, StringComparison.OrdinalIgnoreCase));
        PresetCount.Text = $"常用命令 {Presets.Items.Count}";
        NoMatches.Visibility = Presets.Items.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (Presets.Items.IsEmpty)
        {
            if (Custom.SelectedIndex < 0) { NameInput.Clear(); CommandInput.Clear(); PackageEditor.Visibility = Visibility.Collapsed; }
        }
        else if (Presets.SelectedIndex < 0) Presets.SelectedIndex = 0;
    }

    private bool ValidatePackage()
    {
        if (Presets.SelectedItem is not CommandPreset { NeedsPackage: true } preset ||
            (preset.Resolve(PackageInput.Text) is not null && !CommandInput.Text.Contains("{package}", StringComparison.Ordinal)))
            return true;
        Notify("请填写有效的应用包名，例如 com.example.app。", true);
        PackageInput.Focus();
        return false;
    }

    private void Refresh(List<AdbCommand> items)
    {
        commands = items;
        Custom.ItemsSource = commands;
        ExportButton.IsEnabled = items.Count != 0;
        EmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SelectCommand(object sender, SelectionChangedEventArgs e)
    {
        if (((ListBox)sender).SelectedItem is not AdbCommand selected) return;
        var custom = sender == Custom;
        (custom ? Presets : Custom).SelectedIndex = -1;
        NameInput.Text = selected.Name;
        PackageEditor.Visibility = selected is CommandPreset { NeedsPackage: true } ? Visibility.Visible : Visibility.Collapsed;
        CommandInput.Text = (selected as CommandPreset)?.Resolve(PackageInput.Text) ?? selected.Command;
        SaveButton.Content = custom ? "保存修改" : "保存为自定义";
        DeleteButton.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewClick(object sender, RoutedEventArgs e)
    {
        Presets.SelectedIndex = Custom.SelectedIndex = -1;
        PackageEditor.Visibility = Visibility.Collapsed;
        NameInput.Clear();
        CommandInput.Clear();
        SaveButton.Content = "保存为自定义";
        DeleteButton.Visibility = Visibility.Collapsed;
        NameInput.Focus();
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        if (!ValidatePackage()) return;
        try
        {
            var updated = ReadLibrary();
            var item = new AdbCommand(NameInput.Text, CommandInput.Text);
            int index;
            if (Custom.SelectedItem is AdbCommand original)
            {
                index = updated.IndexOf(original);
                if (index < 0) throw new InvalidOperationException("该命令已在其他窗口修改或删除。请复制内容后新建命令。");
                updated[index] = item;
            }
            else { index = updated.Count; updated.Add(item); }
            Refresh(CommandLibrary.Save(path, updated));
            Custom.SelectedIndex = index;
            Custom.ScrollIntoView(Custom.SelectedItem);
            Notify("已保存自定义命令。");
        }
        catch (Exception ex) { Notify(ex.Message, true); }
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (Custom.SelectedItem is not AdbCommand selected ||
            MessageBox.Show(this, $"删除自定义命令「{selected.Name}」？", "删除命令", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            var latest = ReadLibrary();
            if (!latest.Remove(selected)) throw new InvalidOperationException("该命令已在其他窗口修改或删除。");
            Refresh(CommandLibrary.Save(path, latest));
            NewClick(sender, e);
            Notify("自定义命令已删除。");
        }
        catch (Exception ex) { Notify(ex.Message, true); }
    }

    private void ImportClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new OpenFileDialog { Filter = "ADB 命令文件|*.json", Title = "导入自定义命令（同名保留本地）" };
            if (picker.ShowDialog(this) != true) return;
            var incoming = CommandLibrary.Read(picker.FileName);
            var latest = ReadLibrary();
            var merged = CommandLibrary.Merge(latest, incoming);
            var count = merged.Count - latest.Count;
            if (count > 0)
            {
                var selected = Custom.SelectedItem as AdbCommand;
                Refresh(CommandLibrary.Save(path, merged));
                Custom.SelectedItem = selected;
            }
            Notify($"已导入 {count} 条，跳过同名 {incoming.Count - count} 条。执行前请核对命令。");
        }
        catch (Exception ex) { Notify("导入失败，原列表已保留。" + ex.Message, true); }
    }

    private void ExportClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new SaveFileDialog { Filter = "ADB 命令文件|*.json", Title = "导出自定义命令",
                FileName = "AdbDock-commands.json", OverwritePrompt = true };
            if (picker.ShowDialog(this) != true) return;
            var latest = ReadLibrary();
            CommandLibrary.Save(picker.FileName, latest);
            Notify($"已导出 {latest.Count} 条自定义命令。");
        }
        catch (Exception ex) { Notify(ex.Message, true); }
    }

    private async void RunClick(object sender, RoutedEventArgs e)
    {
        if (pending is not null) { pending.Cancel(); return; }
        if (!ValidatePackage()) return;
        var text = CommandInput.Text;
        var preset = Presets.SelectedItem as CommandPreset;
        var isPreset = preset?.Resolve(PackageInput.Text) == text;
        try { AdbCommand.Parse(text); }
        catch (ArgumentException ex) { Notify(ex.Message, true); return; }
        if (!isPreset &&
            MessageBox.Show(this, $"{DeviceText.Text}\n\n{text}\n\n自定义命令可能修改设备或本机文件。确认执行？",
                "核对目标和命令", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        using var cancellation = new CancellationTokenSource();
        pending = cancellation;
        Library.IsEnabled = Editor.IsEnabled = EditActions.IsEnabled = CopyButton.IsEnabled = false;
        RunButton.Content = "取消执行";
        Output.Clear();
        Notify("正在执行，最长等待 120 秒…");
        try
        {
            var result = await run(text, cancellation.Token);
            if (result.ExitCode == 0 && !cancellation.IsCancellationRequested) RememberCommand(isPreset ? preset : null, text);
            Output.Text = string.Join("\n", new[] { result.Output, result.Error }.Where(value => value.Length > 0)).TrimEnd();
            if (Output.Text.Length == 0) Output.Text = "（无输出）";
            Notify($"退出码 {result.ExitCode} · " + (result.ExitCode == 0 ? "执行完成" : "执行失败"), result.ExitCode != 0);
        }
        catch (OperationCanceledException) { Notify("执行已取消或设备已断开。", true); }
        catch (Exception ex) { Notify(ex.Message, true); }
        finally
        {
            pending = null;
            RunButton.Content = "执行命令";
            Library.IsEnabled = Editor.IsEnabled = EditActions.IsEnabled = true;
            CopyButton.IsEnabled = Output.Text.Length != 0;
        }
    }

    private void RememberCommand(CommandPreset? preset, string text)
    {
        try
        {
            if (preset is not null)
            {
                var index = presets.IndexOf(preset);
                if (index > 0) presets.Move(index, 0);
                Presets.ScrollIntoView(preset);
                if (settings.RecentPresetNames.FirstOrDefault() == preset.Name) return;
                settings.RecentPresetNames = settings.RecentPresetNames.Where(name => name != preset.Name)
                    .Prepend(preset.Name).Take(presets.Count).ToList();
                store.Save(settings);
            }
            else if (Custom.SelectedItem is AdbCommand custom && custom.Command == text)
            {
                var latest = ReadLibrary();
                if (latest.IndexOf(custom) <= 0) return;
                var ordered = latest.Where(item => item != custom).Prepend(custom);
                Refresh(CommandLibrary.Save(path, ordered));
                Custom.SelectedIndex = 0;
                Custom.ScrollIntoView(Custom.SelectedItem);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            store.Log("无法保存命令排序：" + ex.Message);
        }
    }

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(Output.Text); Notify("已复制执行结果。"); }
        catch (Exception ex) { Notify(ex.Message, true); }
    }

    private void Notify(string message, bool error = false)
    {
        Status.Text = message;
        Status.ToolTip = message;
        Status.Foreground = error ? Palette.Red : Palette.Gray;
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
