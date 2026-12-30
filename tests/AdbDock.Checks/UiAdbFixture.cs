using System.Text;
using AdbDock.Core;

public static class UiAdbFixture
{
    // Minimal top-level MP4 boxes for transfer and truncation tests, not a playable video.
    public static byte[] Mp4 => "\0\0\0\u000cftypisom\0\0\0\u0009mdatX\0\0\0\u0009moovX"u8.ToArray();

    public static async Task<int?> RunAsync(string[] args)
    {
        var snapshot = Environment.GetEnvironmentVariable("ADBDOCK_UI_SNAPSHOT");
        if (string.IsNullOrEmpty(snapshot)) return null;
        if (args.Length == 0) return null;
        if (Environment.GetEnvironmentVariable("ADBDOCK_UI_CLIENTS") is { Length: > 0 } clientDirectory)
        {
            Directory.CreateDirectory(clientDirectory);
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            var marker = Path.Combine(clientDirectory, current.Id + ".pid");
            File.WriteAllText(marker + ".tmp",
                current.StartTime.ToUniversalTime().Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            File.Move(marker + ".tmp", marker, true);
        }
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args[0] == "version") { Console.WriteLine("Android Debug Bridge version 1.0.41\nVersion UI-TEST-FIXTURE"); return 0; }
        if (args[0] == "--version") { Console.WriteLine("scrcpy UI-TEST-FIXTURE"); return 0; }
        if (args[0] == "devices")
        {
            var text = await ReadSnapshotAsync(snapshot);
            if (text.StartsWith("ERROR:", StringComparison.Ordinal)) { Console.Error.WriteLine(text[6..]); return 1; }
            Console.WriteLine("List of devices attached"); Console.WriteLine(text); return 0;
        }
        if (args[0] == "track-devices")
        {
            var restart = snapshot + ".restart-tracker";
            while (File.Exists(restart)) await Task.Delay(50);
            string? previous = null;
            while (true)
            {
                if (File.Exists(restart)) return 1;
                var current = await ReadSnapshotAsync(snapshot);
                if (current != previous) { Console.WriteLine(current); Console.WriteLine(); await Console.Out.FlushAsync(); previous = current; }
                await Task.Delay(200);
            }
        }
        if (args.Length < 3) return null;
        if (args[0] == "-t" && ulong.TryParse(args[1], out var id))
        {
            var devices = AdbService.ParseDevices(await ReadSnapshotAsync(snapshot));
            var target = devices.SingleOrDefault(device => device.IsOnline && device.TransportId == id);
            if (target is null) { Console.Error.WriteLine("No such fixture transport."); return 1; }
            if (args[2] == "get-serialno") { Console.WriteLine(target.Serial); return 0; }
            args = ["-s", target.Serial, .. args[2..]];
        }
        if (args[0] != "-s") return null;
        if (args is ["-s", var device, "shell", "-tt", "screenrecord", "--time-limit", "180", var remote])
        {
            File.WriteAllText(snapshot + ".record", device + " " + remote);
            return Console.OpenStandardInput().ReadByte() == 3 ? 0 : 1;
        }
        if (args is ["-s", var source, "exec-out", "cat", var video] &&
            File.ReadAllText(snapshot + ".record") == source + " " + video)
        {
            await using var output = Console.OpenStandardOutput();
            await output.WriteAsync(Mp4);
            return 0;
        }
        if (args is ["-s", var owner, "shell", "rm", "-f", var temp] &&
            File.ReadAllText(snapshot + ".record") == owner + " " + temp)
        {
            File.Delete(snapshot + ".record");
            return 0;
        }
        if (args is ["-s", var appTarget, "shell", "pm path com.example.app"])
        {
            Console.WriteLine("package:/data/app/com.example.app/base.apk on " + appTarget);
            return 0;
        }
        if (args is ["-s", _, "shell", "pm path com.example.missing"]) return 1;
        if (args is ["-s", var targetSerial, "shell", "am start -a android.settings.SETTINGS"])
        {
            Console.WriteLine("Settings opened on " + targetSerial);
            return 0;
        }
        if (args is ["-s", var selected, "shell", "getprop ro.product.model"])
        {
            Console.WriteLine("UI Fixture Phone " + selected);
            return 0;
        }
        if (args is ["-s", var serial, "exec-out", "screencap", "-p"])
        {
            File.AppendAllText(snapshot + ".screenshots", serial + Environment.NewLine);
            await using var stdout = Console.OpenStandardOutput();
            await stdout.WriteAsync(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAABElEQVR4nGP4TRdsqgAAAA1JREFUz8vF8K+BQQsADjoCvxUYwlsAAAAASUVORK5CYII="));
            return 0;
        }
        if (args is ["-s", "UI-C", "install", "-r", var apk] && apk == snapshot + ".apk")
        {
            File.Create(apk + ".started").Dispose();
            while (File.Exists(apk)) await Task.Delay(50);
            Console.WriteLine("Success");
            return 0;
        }
        if (args is ["-s", "UI-C", "--window-title", "ADB Dock · UI-C"])
        {
            File.WriteAllText(snapshot + ".mirror-pid", Environment.ProcessId.ToString());
            Console.WriteLine("INFO: Renderer: test");
            await Console.Out.FlushAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan);
            return 0;
        }
        if (args[2] == "shell" && args.Length >= 5 && args[3] == "getprop")
        {
            Console.WriteLine(args[4] switch { "ro.product.model" => "UI Fixture Phone " + args[1], "ro.product.manufacturer" => "Test Only", "ro.build.version.release" => "15", "ro.build.version.sdk" => "35", _ => "" });
            return 0;
        }
        if (args[2] == "shell" && args.Length >= 5 && args[3] == "cat")
        {
            if (args[4] == "/proc/stat")
            {
                var ticks = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 10;
                Console.WriteLine($"cpu  {ticks * 2 + 100} 0 {ticks + 50} {ticks * 7 + 200} 0 0 0 0 0 0");
                return 0;
            }
            if (args[4] == "/proc/meminfo")
            {
                Console.WriteLine("MemTotal: 8192000 kB\nMemAvailable: 3072000 kB\nMemFree: 1024000 kB");
                return 0;
            }
        }
        if (args[2] == "shell" && args.Length >= 5 && args[3] == "dumpsys" && args[4] == "battery")
        {
            Console.WriteLine("Current Battery Service state:\n  level: 75\n  scale: 100\n  temperature: 315\n  voltage: 4100\n  status: 2");
            return 0;
        }
        if (args[2] == "logcat")
        {
            for (var i = 0; ; i++) { Console.WriteLine($"11-17 15:00:00.000 100 100 I UiFixture: {args[1]} test log {i}"); await Console.Out.FlushAsync(); await Task.Delay(150); }
        }
        Console.Error.WriteLine("Unsupported UI fixture command.");
        return 1;
    }

    private static async Task<string> ReadSnapshotAsync(string path)
    {
        // The UI runner atomically replaces this file while the listener is reading it.
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }
}
