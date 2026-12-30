using System.Buffers.Binary;
using System.Globalization;

namespace AdbDock.Core;

public sealed partial class AdbOperations
{
    public const int RecordingSeconds = 180;
    private readonly HashSet<DeviceTarget> _recording = [];

    // A stop request finalizes the MP4. Cancellation ends the session without contacting a replacement transport.
    public Task<string?> RecordScreenAsync(string serial, string destination, Task stop, Action? saving = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (!string.Equals(Path.GetExtension(destination), ".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("请选择 MP4 文件。", nameof(destination));
        var path = Path.GetFullPath(destination);
        return WithDeviceAsync<string?>(serial, async (connection, token) =>
        {
            var target = connection.Target;
            lock (_sync)
                if (!_recording.Add(target)) throw new InvalidOperationException("此设备正在录屏。");
            var remote = $"/data/local/tmp/AdbDock-{Guid.NewGuid():N}.mp4";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await CaptureVideoAsync(target, remote, stop, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                saving?.Invoke();
                try
                {
                    await ProcessRunner.RunBinaryToFileAsync(_adbPath, target.Arguments("exec-out", "cat", remote),
                        path, TimeSpan.FromMinutes(3), token, ValidateMp4).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new IOException($"录屏未保存到电脑，设备文件保留在 {remote}\n{ex.Message}", ex);
                }

                try
                {
                    var cleanup = await ProcessRunner.RunAsync(_adbPath, target.Arguments("shell", "rm", "-f", remote),
                        TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
                    cleanup.EnsureSuccess();
                    return null;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    return $"设备上的临时文件未清理：{remote}\n{ex.Message}";
                }
            }
            finally { lock (_sync) _recording.Remove(target); }
        }, queued: false, cancellationToken);
    }

    private async Task CaptureVideoAsync(DeviceTarget target, string remote, Task stop, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(RecordingSeconds + 20));
        var args = target.Arguments("shell", "-tt", "screenrecord", "--time-limit",
            RecordingSeconds.ToString(CultureInfo.InvariantCulture), remote);
        using var process = ProcessRunner.Start(_adbPath, args, redirectInput: true);
        var output = ProcessRunner.ReadAsync(process.StandardOutput, timeout.Token, 8192);
        var error = ProcessRunner.ReadAsync(process.StandardError, timeout.Token, 8192);
        var exited = process.WaitForExitAsync(timeout.Token);
        try
        {
            // Ctrl+C goes only to this remote PTY. Killing the client immediately can leave an unfinished MP4.
            if (await Task.WhenAny(exited, stop).ConfigureAwait(false) == stop && !process.HasExited)
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    var input = process.StandardInput.BaseStream;
                    await input.WriteAsync(new byte[] { 3 }, timeout.Token).ConfigureAwait(false);
                    await input.FlushAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (IOException) when (process.HasExited) { }
            }
            await Task.WhenAll(exited, output, error).ConfigureAwait(false);
            if (process.ExitCode != 0 && !(stop.IsCompleted && process.ExitCode == 130))
                new ProcessResult(process.ExitCode, await output, await error).EnsureSuccess();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"录屏停止超时，请检查设备文件 {remote}。");
        }
        finally
        {
            timeout.Cancel();
            await ProcessRunner.StopClientAsync(process).ConfigureAwait(false);
            await ProcessRunner.ObserveAsync(exited, output, error).ConfigureAwait(false);
        }
    }

    private static void ValidateMp4(Stream stream, CancellationToken token)
    {
        // Check top-level boxes without loading video data into memory.
        Span<byte> header = stackalloc byte[8];
        Span<byte> extended = stackalloc byte[8];
        bool type = false, metadata = false, media = false;
        while (stream.Position < stream.Length)
        {
            token.ThrowIfCancellationRequested();
            var remaining = stream.Length - stream.Position;
            stream.ReadExactly(header);
            var size = (long)BinaryPrimitives.ReadUInt32BigEndian(header);
            var tag = header[4..];
            var headerSize = 8;
            if (size == 1)
            {
                stream.ReadExactly(extended);
                size = BinaryPrimitives.ReadInt64BigEndian(extended);
                headerSize = 16;
            }
            else if (size == 0) size = remaining;
            if (size < headerSize || size > remaining) throw new InvalidDataException("录屏 MP4 数据不完整。");
            type |= tag.SequenceEqual("ftyp"u8);
            metadata |= tag.SequenceEqual("moov"u8) && size > headerSize;
            media |= tag.SequenceEqual("mdat"u8) && size > headerSize;
            stream.Seek(size - headerSize, SeekOrigin.Current);
        }
        if (!type || !metadata || !media) throw new InvalidDataException("未获得完整视频，请稍后再停止录屏或检查设备支持情况。");
    }
}
