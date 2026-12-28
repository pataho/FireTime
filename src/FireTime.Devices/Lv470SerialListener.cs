using System.Diagnostics;
using System.IO.Ports;
using FireTime.Protocol;

namespace FireTime.Devices;

/// <summary>Read-only serial worker. No writes or protocol probes. Owns the port on a background thread.</summary>
public static class Lv470SerialListener
{
    public static string[] ListPorts() => SerialPort.GetPortNames()
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();

    public static Task ListenAsync(string portName, Action opened, Action<IReadOnlyList<Lv470Frame>> received,
        Action<Exception> failed, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            using var port = new SerialPort(portName, 9600, Parity.None, 8, StopBits.One)
            {
                Handshake = Handshake.None, DtrEnable = false, RtsEnable = false, ReadTimeout = 100
            };
            cancellationToken.ThrowIfCancellationRequested();
            port.Open();
            cancellationToken.ThrowIfCancellationRequested();
            opened();
            var parser = new Lv470StreamDecoder();
            var buffer = new byte[256];
            long lastRead = Stopwatch.GetTimestamp();
            bool gapFlushed = true;

            void FlushIfQuiet()
            {
                if (!gapFlushed && Stopwatch.GetElapsedTime(lastRead) >= TimeSpan.FromMilliseconds(300))
                {
                    var frames = parser.FlushGap();
                    if (frames.Count > 0) received(frames);
                    gapFlushed = true;
                }
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    int count = port.Read(buffer, 0, buffer.Length);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (count == 0) throw new IOException("Serial port returned no data.");
                    FlushIfQuiet();
                    var frames = parser.Feed(buffer.AsSpan(0, count));
                    lastRead = Stopwatch.GetTimestamp();
                    gapFlushed = false;
                    if (frames.Count > 0) received(frames);
                }
                catch (TimeoutException) { FlushIfQuiet(); }
            }
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            // Expected cancellation, including driver errors during teardown.
            _ = ex;
        }
        catch (Exception ex) { failed(ex); }
    });
}
