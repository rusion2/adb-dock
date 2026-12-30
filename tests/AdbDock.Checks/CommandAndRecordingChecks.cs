using AdbDock.Core;

public static partial class OperationsChecks
{
    private static async Task CommandsAsync(FakeTool fake, string directory)
    {
        const string serial = "selected 手机 & device";
        await using var operations = new AdbOperations(fake.Executable);
        operations.UpdateOnlineDevices([serial]);
        var presets = AdbCommand.Presets;
        Check(presets.Count == 200 && presets.DistinctBy(item => item.Name).Count() == presets.Count &&
            presets.DistinctBy(item => item.Command).Count() == presets.Count, "Presets use unique names and commands.");
        Check(presets.DistinctBy(item => item.Category).Count() == 10 && presets.Count(p => p.NeedsPackage) == 21,
            "Expected categories and app-specific commands.");
        foreach (var item in presets)
        {
            var resolved = item.Resolve("com.example.app_2");
            Check(resolved != null && !resolved.Contains('{') && resolved.Contains("com.example.app_2") == item.NeedsPackage,
                "Only app-specific presets substitute the package name.");
            AdbCommand.Parse(resolved!);
        }
        var pathPreset = presets.Single(item => item.Command == "shell pm path {package}");
        foreach (var invalid in new[] { "", "a..b", ".example", "a.", "a b", "a|id", "a;id", "a$(id)", "-n", "a\nb", new string('a', 256) })
            Check(pathPreset.Resolve(invalid) == null, "Only a package name can be inserted into a preset.");
        const string remote = "pm list packages | grep 'a b'";
        var task = operations.RunCommandAsync(serial, "adb shell " + remote);
        var peer = await fake.NextAsync();
        EqualArguments(peer, "-s", serial, "shell", remote);
        await peer.SendAsync(output: new string('x', 160000), error: "reason", exitCode: 3);
        var result = await task.WaitAsync(Deadline);
        Check(result.ExitCode == 3 && result.Error == "reason" && result.Output.Length < 132000 &&
            result.Output.EndsWith("已截断"), "Bounded output and stderr survive nonzero exit.");
        Check(AdbCommand.Parse("""adb.exe push "C:\a b\file" /sdcard/""").SequenceEqual(
            new[] { "push", @"C:\a b\file", "/sdcard/" }), "A quoted path stays a single argument.");
        foreach (var bad in new[] { "adb -s other shell ls", "-t 47 shell ls", "kill-server", "adb devices",
            "shell", "adb shell ls\nadb shell id", "push \"abc", " " })
            await ExpectAsync<ArgumentException>(() => operations.RunCommandAsync(serial, bad));
        Check(fake.Count == 1, "Invalid commands never start an ADB client.");
    }

    private static async Task CommandFilesAsync(FakeTool fake, string directory)
    {
        var path = Path.Combine(directory, "命令.json");
        AdbCommand[] original = [new("分辨率", "adb shell wm size"), new("Model", "shell getprop ro.product.model")];
        CommandLibrary.Save(path, original);
        var saved = CommandLibrary.Read(path);
        Check(saved.SequenceEqual(original), "Custom commands round-trip.");
        var merged = CommandLibrary.Merge(saved, [new("model", "shell wm density"), new("电池", "shell dumpsys battery")]);
        Check(merged.Count == 3 && merged[1] == original[1], "Existing items win name conflicts.");
        await ExpectAsync<InvalidDataException>(() => Task.FromResult(CommandLibrary.Save(path, original.Concat(original))));
        Check(CommandLibrary.Read(path).SequenceEqual(original), "Invalid saves preserve existing commands.");
        var badPath = Path.Combine(directory, "bad.json");
        await File.WriteAllTextAsync(badPath, """[{"name":"合法","command":"get-state"},null]""");
        await ExpectAsync<ArgumentException>(() => Task.FromResult(CommandLibrary.Read(badPath)));
        await File.WriteAllTextAsync(badPath, "{]");
        await ExpectAsync<InvalidDataException>(() => Task.FromResult(CommandLibrary.Read(badPath)));
        Check(fake.Count == 0, "Reading and merging files never executes commands.");
    }

    private static async Task RecordingAsync(FakeTool fake, string directory)
    {
        const string serial = "record";
        var file = Path.Combine(directory, "video.mp4");
        await using var operations = new AdbOperations(fake.Executable);
        operations.ApplySnapshot(OnlineTransport(serial, 41));
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var recording = operations.RecordScreenAsync(serial, file, stop.Task);
        var capture = await fake.NextAsync();
        var remote = capture.Invocation.Arguments.Last();
        EqualArguments(capture, "-t", "41", "shell", "-tt", "screenrecord", "--time-limit", "180", remote);
        Check(remote.StartsWith("/data/local/tmp/AdbDock-") && remote.EndsWith(".mp4"), "Scoped temporary file.");
        await ExpectAsync<InvalidOperationException>(() => operations.RecordScreenAsync(serial, file, stop.Task));
        var query = operations.RunCommandAsync(serial, "get-state");
        var state = await fake.NextAsync();
        EqualArguments(state, "-t", "41", "get-state");
        await state.SendAsync(exitCode: 0);
        await query.WaitAsync(Deadline);
        await capture.SendAsync(exitCode: 0);
        var download = await fake.NextAsync();
        EqualArguments(download, "-t", "41", "exec-out", "cat", remote);
        await download.SendAsync(binary: UiAdbFixture.Mp4, exitCode: 0);
        var cleanup = await fake.NextAsync();
        EqualArguments(cleanup, "-t", "41", "shell", "rm", "-f", remote);
        await cleanup.SendAsync(exitCode: 0);
        Check(await recording.WaitAsync(Deadline) is null && File.ReadAllBytes(file).SequenceEqual(UiAdbFixture.Mp4),
            "Automatic completion saves the exact supplied bytes.");

        var invalid = operations.RecordScreenAsync(serial, file, stop.Task);
        await (await fake.NextAsync()).SendAsync(exitCode: 0);
        await (await fake.NextAsync()).SendAsync(binary: UiAdbFixture.Mp4[..^1], exitCode: 0);
        await ExpectAsync<IOException>(() => invalid);
        Check(File.ReadAllBytes(file).SequenceEqual(UiAdbFixture.Mp4) && Directory.GetFiles(directory).Length == 1,
            "Truncated video preserves existing output and removes temporary download.");

        var canceled = operations.RecordScreenAsync(serial, file, stop.Task);
        var client = await fake.NextAsync();
        operations.ApplySnapshot(OnlineTransport(serial, 42));
        await ExpectAsync<OperationCanceledException>(() => canceled);
        await client.WaitForExitAsync();
        Check(fake.Count == 7, "No stale download or cleanup against replacement transport.");
    }
}
