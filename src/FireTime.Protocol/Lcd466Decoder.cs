// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Protocol;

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
public readonly record struct TargetStatus(bool L1Error, bool P1Error, bool L2Error, bool P2Error);

/// <summary>Pure decoders for observed LCD466/4 messages, not a stream parser.</summary>
public static class Lcd466Decoder
{
    public static bool TryDecodeConfiguration(ReadOnlySpan<byte> message, out TimerConfiguration value)
    {
        value = default;
        if (message.Length != 2 || message[0] != 0x5A)
            return false;
        int b = message[1];
        int seconds = ((b >> 4) & 7) * 60 + ((b & 0x80) != 0 ? 30 : 0);
        var mode = (LaneMode)(b & 15);
        if (seconds is < 120 or > 300 || !Enum.IsDefined(mode))
            return false;
        value = new(seconds, mode);
        return true;
    }

    public static bool TryDecodeOneAttackResult(ReadOnlySpan<byte> message, LaneMode? mode, out AttackResult value)
    {
        value = default;
        if (mode != LaneMode.OneAttack || message.Length != 5 || message[0] != 0xBA || message[1] > 5)
            return false;
        int ms = 0;
        foreach (byte b in message[2..])
        {
            int high = b >> 4, low = b & 15;
            if (high > 9 || low > 9)
                return false;
            ms = ms * 100 + high * 10 + low;
        }
        int id = message[1];
        AttackSide? firstSide = (id % 3) switch { 0 => AttackSide.Left, 1 => AttackSide.Right, _ => null };
        value = new(id / 3 + 1, firstSide, ms);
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
    public static int? DecodeTargetLedCount(byte b) => b switch { 0xAD => 2, 0xAF => 4, _ => null };
    public static bool? DecodeFirstTargetFlashes(byte b) => b switch { 0xA3 => false, 0xA4 => true, _ => null };
    public static InfoDisplayMode? DecodeInfoDisplay(byte b) => b switch
    {
        0xA6 => InfoDisplayMode.SideAndOverall, 0xA7 => InfoDisplayMode.SidesOnly, _ => null
    };
    public static bool? DecodeBottomRowTime(byte b) => b switch { 0xA8 => false, 0xA9 => true, _ => null };
}
