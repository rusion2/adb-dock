using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AdbDock.Core;

public sealed record CommandPreset(string Name, string Command, string Category) : AdbCommand(Name, Command)
{
    private const string PackageToken = "{package}";
    public bool NeedsPackage => Command.Contains(PackageToken, StringComparison.Ordinal);

    public string? Resolve(string packageName)
    {
        if (!NeedsPackage) return Command;
        var value = packageName.Trim();
        if (value.Length > 255 || !Regex.IsMatch(value, @"\A[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z][A-Za-z0-9_]*)*\z"))
            return null;
        return Command.Replace(PackageToken, value, StringComparison.Ordinal);
    }
}

public record AdbCommand(string Name, string Command)
{
    public const int NameLimit = 64;
    public const int CommandLimit = 2048;
    public static IReadOnlyList<CommandPreset> Presets { get; } = LoadPresets();

    private static CommandPreset[] LoadPresets()
    {
        // The offline HTML prototype reads the same array. Only parse the embedded JSON here.
        using var reader = new StreamReader(typeof(AdbCommand).Assembly.GetManifestResourceStream("AdbDock.CommandPresets")!);
        var source = reader.ReadToEnd();
        var json = source.AsSpan()[source.IndexOf('[')..(source.LastIndexOf(']') + 1)];
        return JsonSerializer.Deserialize<CommandPreset[]>(json, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("内置命令列表无效。");
    }

    public static string[] Parse(string command)
    {
        var text = SingleLine(command, CommandLimit, "命令");
        var verb = TakeWord(ref text);
        if (verb.Equals("adb", StringComparison.OrdinalIgnoreCase) || verb.Equals("adb.exe", StringComparison.OrdinalIgnoreCase))
            verb = TakeWord(ref text);

        // ADB joins the remote command into a shell string. Preserve all Android quoting, including pipes.
        if (verb is "shell" or "exec-out")
        {
            if (text.Length == 0) throw new ArgumentException("请填写要在设备上执行的命令。");
            return [verb, text];
        }
        if ((verb is "get-state" or "get-serialno" or "get-devpath") && text.Length == 0) return [verb];
        if (verb is not ("logcat" or "install" or "uninstall" or "push" or "pull" or "forward" or "reverse"))
            throw new ArgumentException("请使用设备命令，例如 adb shell wm size。设备由面板指定，不支持全局选项或服务器命令。");

        // These subcommands consume argv locally. Group quoted paths without interpreting Windows shell syntax.
        var arguments = new List<string> { verb };
        var word = new StringBuilder();
        char quote = '\0';
        foreach (var c in text)
        {
            if (quote != '\0')
            {
                if (quote == c) quote = '\0';
                else word.Append(c);
            }
            else if (c is '"' or '\'') quote = c;
            else if (c != ' ') word.Append(c);
            else if (word.Length > 0) { arguments.Add(word.ToString()); word.Clear(); }
        }
        if (quote != '\0') throw new ArgumentException("命令中的引号未闭合。");
        if (word.Length > 0) arguments.Add(word.ToString());
        return arguments.ToArray();
    }

    private static string TakeWord(ref string text)
    {
        var end = text.IndexOf(' ');
        var word = end < 0 ? text : text[..end];
        text = end < 0 ? "" : text[end..].TrimStart();
        return word;
    }

    internal static string SingleLine(string? value, int limit, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit ||
            value.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029' or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069'))
            throw new ArgumentException($"{label}须为 1–{limit} 个字符的单行文本。");
        return value.Trim();
    }
}

public static class CommandLibrary
{
    private const int MaxCommands = 200;
    private const int MaxBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static List<AdbCommand> Read(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > MaxBytes) throw new InvalidDataException("命令文件不能超过 1 MiB。");
        try
        {
            var items = JsonSerializer.Deserialize<List<AdbCommand>>(file, Json);
            return Validate(items ?? throw new InvalidDataException("请选择 JSON 命令数组。"));
        }
        catch (JsonException ex) { throw new InvalidDataException("命令文件格式无效，请选择导出的 JSON 文件。", ex); }
    }

    public static List<AdbCommand> Save(string path, IEnumerable<AdbCommand> entries)
    {
        var items = Validate(entries);
        var data = JsonSerializer.SerializeToUtf8Bytes(items, Json);
        if (data.Length > MaxBytes) throw new InvalidDataException("命令文件不能超过 1 MiB。");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
        return items;
    }

    public static List<AdbCommand> Merge(IEnumerable<AdbCommand> existing, IEnumerable<AdbCommand> incoming) =>
        Validate(existing.Concat(incoming).DistinctBy(item => item.Name, StringComparer.OrdinalIgnoreCase));

    private static List<AdbCommand> Validate(IEnumerable<AdbCommand> entries)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<AdbCommand>();
        foreach (var entry in entries)
        {
            if (result.Count >= MaxCommands) throw new InvalidDataException($"最多保存 {MaxCommands} 条自定义命令。");
            var name = AdbCommand.SingleLine(entry?.Name, AdbCommand.NameLimit, "名称");
            var command = AdbCommand.SingleLine(entry?.Command, AdbCommand.CommandLimit, "命令");
            AdbCommand.Parse(command);
            if (!names.Add(name)) throw new InvalidDataException("自定义命令名称重复：" + name);
            result.Add(new(name, command));
        }
        return result;
    }
}
