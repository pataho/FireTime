// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Diagnostics;
using System.IO.Ports;
using FireTime.Protocol;

namespace FireTime.Devices;

/// <summary>Read-only serial worker. No writes or protocol probes. Owns the port on a background thread.</summary>
public static class SerialTimingListener
{
    public static string[] ListPorts() => SerialPort.GetPortNames()
        .Distinct(PortNameComparer).OrderBy(p => p, PortNameComparer).ToArray();

    private static StringComparer PortNameComparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static Task ListenAsync(TimingDeviceProfile profile, string portName, Action opened, Action<IReadOnlyList<TimingMessage>> received,
        Action<Exception> failed, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            using var port = new SerialPort(portName, profile.Serial.BaudRate,
                Enum.Parse<Parity>(profile.Serial.Parity.ToString()), profile.Serial.DataBits,
                Enum.Parse<StopBits>(profile.Serial.StopBits.ToString()))
            {
                Handshake = Handshake.None, DtrEnable = false, RtsEnable = false, ReadTimeout = 100
            };
            cancellationToken.ThrowIfCancellationRequested();
            port.Open();
            cancellationToken.ThrowIfCancellationRequested();
            opened();
            var parser = profile.CreateDecoder();
            var buffer = new byte[256];
            long lastRead = Stopwatch.GetTimestamp();
            bool gapFlushed = true;
            long lastPresenceCheck = Stopwatch.GetTimestamp();
            int absentChecks = 0;

            void VerifyPortPresence()
            {
                if (Stopwatch.GetElapsedTime(lastPresenceCheck) < TimeSpan.FromSeconds(1)) return;
                lastPresenceCheck = Stopwatch.GetTimestamp();
                // Some USB serial drivers report only read timeouts after unplugging.
                // Two consecutive successful enumerations without the port are evidence
                // of removal. A failed enumeration or ordinary RX silence is not.
                string[] available;
                try { available = ListPorts(); }
                catch (Exception) { absentChecks = 0; return; }
                absentChecks = available.Contains(portName, PortNameComparer) ? 0 : absentChecks + 1;
                if (absentChecks >= 2) throw new IOException("Serial port is no longer available.");
            }


            void FlushIfQuiet()
            {
                if (!gapFlushed && Stopwatch.GetElapsedTime(lastRead) >= TimeSpan.FromMilliseconds(profile.Serial.GapMilliseconds))
                {
                    var frames = parser.FlushGap();
                    if (frames.Count > 0) received(frames);
                    gapFlushed = true;
                }
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                VerifyPortPresence();
                try
                {
                    int count = port.Read(buffer, 0, buffer.Length);
                    // Complete the read already in flight even when stop was requested.
                    // The loop will not issue another read after cancellation.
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
