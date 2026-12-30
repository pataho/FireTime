// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.


namespace FireTime.Protocol;

/// <summary>Domain messages emitted by a device-specific decoder. Raw bytes are diagnostic only.</summary>
public enum TimingMessageKind { Configuration, Start, Reset, Preparation, Recall, Targets, AttackResult, Unknown, RecognizableTime, InvalidConfiguration, InvalidResult, RelayResult, SideResult }

public sealed record TimingSettings(TimerConfiguration Configuration, bool? SwitchingTargets = null,
    bool? TargetTime = null, byte? TargetTimeAnomaly = null, int? TargetLedCount = null,
    bool? FinalTimeFlashes = null, InfoDisplayMode? InfoDisplay = null, bool? BottomRowTime = null);

public sealed record TimingMessage(TimingMessageKind Kind, byte[] Bytes,
    TimingSettings? Settings = null, AttackResult? Result = null, TargetStatus? Targets = null, RelayResult? Relay = null, SideResult? Side = null);

public interface ITimingProtocolDecoder
{
    IReadOnlyList<TimingMessage> Feed(ReadOnlySpan<byte> bytes);
    IReadOnlyList<TimingMessage> FlushGap();
}

public enum DeviceParity { None, Odd, Even, Mark, Space }
public enum DeviceStopBits { One, OnePointFive, Two }

/// <summary>Receive-only transport settings; no flow control or active DTR/RTS.</summary>
public sealed record SerialReceiveSettings(int BaudRate, int DataBits, DeviceParity Parity,
    DeviceStopBits StopBits, int GapMilliseconds);

public sealed record TimingDeviceProfile(string Id, string DisplayName, SerialReceiveSettings Serial,
    Func<ITimingProtocolDecoder> CreateDecoder, int PreparationOffsetSeconds, int MaximumElapsedMilliseconds, TimingDeviceCapabilities Capabilities);

public static class TimingDeviceProfiles
{
    public const string Lv470Id = "lv-4.70";
    public static TimingDeviceProfile Lv470 { get; } = new(Lv470Id, "LV 4.70",
        new(9600, 8, DeviceParity.None, DeviceStopBits.One, 300),
        () => new Lv470ProtocolDecoder(), 1, 999_999,
        new(Array.AsReadOnly(TimingModes.All.Select(m => m.Mode).ToArray()), true, true, true,
            DeviceSetting.All, new("L", "P", "C")));

    public static TimingDeviceProfile Default => Lv470;
    public static IReadOnlyList<TimingDeviceProfile> All { get; } = Array.AsReadOnly(new[] { Lv470 });
    public static TimingDeviceProfile? Find(string? id) => All.FirstOrDefault(p => p.Id == id);
}
