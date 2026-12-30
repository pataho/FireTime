// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Protocol;

// Existing numeric mode values are stable history identifiers, not a wire contract.
public enum LaneMode : byte
{
    OneLane = 1,
    TwoLanes = 2,
    ThreeLanes = 3,
    FourLanes = 4,
    OneAttack = 0xA,
    TwoAttacks = 0xC
}

public enum InfoDisplayMode { SideAndOverall, SidesOnly }

public enum AttackSide { Right, Left }
public readonly record struct TimerConfiguration(int PreparationSeconds, LaneMode Mode);
/// <summary>First-side or final attack time. A final message has no encoded side.</summary>
public readonly record struct AttackResult(int Lane, AttackSide? FirstSide, int Milliseconds);
public readonly record struct RelayResult(int Lane, int Milliseconds);
public readonly record struct TargetStatus(bool L1Error, bool P1Error, bool L2Error, bool P2Error);

public enum MeasurementKind { Attack, IndependentLanes }

/// <summary>Sport measurement topology, independent of how any device encodes it.
/// LaneCount describes available physical lanes; a selecting attack completes one of them.</summary>
public sealed record TimingModeDefinition(LaneMode Mode, MeasurementKind Kind, int LaneCount, bool SelectLaneOnFirstResult = false)
{
    public int RequiredResults => SelectLaneOnFirstResult ? 1 : LaneCount;
    public int RelayLaneCount => Kind == MeasurementKind.IndependentLanes ? LaneCount : 0;
    public bool ContainsLane(int lane) => lane >= 1 && lane <= LaneCount;
}

public static class TimingModes
{
    public const int MaximumSupportedMilliseconds = 999_999;
    public static IReadOnlyList<TimingModeDefinition> All { get; } = Array.AsReadOnly(new[]
    {
        new TimingModeDefinition(LaneMode.OneLane, MeasurementKind.IndependentLanes, 1),
        new TimingModeDefinition(LaneMode.TwoLanes, MeasurementKind.IndependentLanes, 2),
        new TimingModeDefinition(LaneMode.ThreeLanes, MeasurementKind.IndependentLanes, 3),
        new TimingModeDefinition(LaneMode.FourLanes, MeasurementKind.IndependentLanes, 4),
        new TimingModeDefinition(LaneMode.OneAttack, MeasurementKind.Attack, 2, true),
        new TimingModeDefinition(LaneMode.TwoAttacks, MeasurementKind.Attack, 2)
    });
    public static TimingModeDefinition? Find(LaneMode? mode) => All.FirstOrDefault(m => m.Mode == mode);
    public static int RelayLaneCount(LaneMode? mode) => Find(mode)?.RelayLaneCount ?? 0;
}

/// <summary>Absolute captured side time. Unlike a first/final pair, its side is explicit.</summary>
public readonly record struct SideResult(int Lane, AttackSide Side, int Milliseconds);

[Flags]
public enum DeviceSetting
{
    None = 0, SwitchingTargets = 1, TargetTime = 2, TargetLedCount = 4,
    FinalTimeFlashes = 8, InfoDisplay = 16, BottomRowTime = 32,
    All = SwitchingTargets | TargetTime | TargetLedCount | FinalTimeFlashes | InfoDisplay | BottomRowTime
}

public sealed record TimingDisplayLabels(string Left, string Right, string Overall);

/// <summary>Only verified capabilities are registered. No implied support for other devices.</summary>
public sealed record TimingDeviceCapabilities(IReadOnlyList<LaneMode> SupportedModes,
    bool Preparation, bool Recall, bool TargetStatus, DeviceSetting Settings,
    TimingDisplayLabels? DisplayLabels = null, int MaximumResultMilliseconds = TimingModes.MaximumSupportedMilliseconds)
{
    public bool Supports(LaneMode mode) => SupportedModes.Contains(mode);
    public bool HasSetting(DeviceSetting setting) => (Settings & setting) == setting;
}
