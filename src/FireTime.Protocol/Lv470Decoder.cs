// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Protocol;

/// <summary>Pure decoders for observed LV 4.70 messages, not a stream parser.</summary>
public static class Lv470Decoder
{
    public static bool TryDecodeConfiguration(ReadOnlySpan<byte> message, out TimerConfiguration value)
    {
        value = default;
        if (message.Length != 2 || message[0] != 0x5A)
            return false;
        int b = message[1];
        int seconds = ((b >> 4) & 7) * 60 + ((b & 0x80) != 0 ? 30 : 0);
        LaneMode? mode = (b & 15) switch
        {
            1 => LaneMode.OneLane, 2 => LaneMode.TwoLanes, 3 => LaneMode.ThreeLanes, 4 => LaneMode.FourLanes,
            0xA => LaneMode.OneAttack, 0xC => LaneMode.TwoAttacks, _ => null
        };
        if (seconds is < 120 or > 300 || mode is null)
            return false;
        value = new(seconds, mode.Value);
        return true;
    }

    public static bool TryDecodeOneAttackResult(ReadOnlySpan<byte> message, LaneMode? mode, out AttackResult value)
    {
        return TryDecodeAttackResult(message, mode == LaneMode.OneAttack ? mode : null, out value);
    }

    public static bool TryDecodeAttackResult(ReadOnlySpan<byte> message, LaneMode? mode, out AttackResult value)
    {
        value = default;
        if (mode is not (LaneMode.OneAttack or LaneMode.TwoAttacks) || !TryDecodeTime(message, out int ms) || message[1] > 5)
            return false;
        int id = message[1];
        AttackSide? firstSide = (id % 3) switch { 0 => AttackSide.Left, 1 => AttackSide.Right, _ => null };
        value = new(id / 3 + 1, firstSide, ms);
        return true;
    }

    public static int RelayLaneCount(LaneMode? mode) => TimingModes.RelayLaneCount(mode);

    public static bool TryDecodeRelayResult(ReadOnlySpan<byte> message, LaneMode? mode, out RelayResult value)
    {
        value = default;
        if (!TryDecodeTime(message, out int ms) || message[1] < 6 || message[1] >= 6 + RelayLaneCount(mode))
            return false;
        value = new(message[1] - 5, ms);
        return true;
    }

    public static bool IsResult(ReadOnlySpan<byte> message, LaneMode? mode) =>
        TryDecodeAttackResult(message, mode, out _) || TryDecodeRelayResult(message, mode, out _);

    private static bool TryDecodeTime(ReadOnlySpan<byte> message, out int ms)
    {
        ms = 0;
        if (message.Length != 5 || message[0] != 0xBA) return false;
        foreach (byte b in message[2..])
        {
            int high = b >> 4, low = b & 15;
            if (high > 9 || low > 9)
                return false;
            ms = ms * 100 + high * 10 + low;
        }
        return true;
    }

    public static bool TryDecodeTargetStatus(byte b, out TargetStatus value)
    {
        value = default;
        if (b is < 0xD0 or > 0xDF)
            return false;
        value = new((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0);
        return true;
    }

    public static bool? DecodeSwitchingTargets(byte b) => b switch { 0xA1 => false, 0xA2 => true, _ => null };
    public static bool? DecodeTargetTime(byte b) => b switch { 0xAC => false, 0xAE => true, _ => null };
    // Exact switching-target/target-time pairs observed during physical Alpha.6 tests.
    public static bool? DecodeTargetTime(byte switching, byte targetTime) =>
        (switching, targetTime) switch
        {
            (0xA1, 0xF4) or (0xA2, 0xFF) => true,
            (0xA1, 0xD4) or (0xA2, 0xDF) => false,
            _ => DecodeTargetTime(targetTime)
        };
    public static int? DecodeTargetLedCount(byte b) => b switch { 0xAD => 2, 0xAF => 4, _ => null };
    public static bool? DecodeFinalTimeFlashes(byte b) => b switch { 0xA3 => false, 0xA4 => true, _ => null };
    public static InfoDisplayMode? DecodeInfoDisplay(byte b) => b switch
    {
        0xA6 => InfoDisplayMode.SideAndOverall, 0xA7 => InfoDisplayMode.SidesOnly, _ => null
    };
    public static bool? DecodeBottomRowTime(byte b) => b switch { 0xA8 => false, 0xA9 => true, _ => null };
}


