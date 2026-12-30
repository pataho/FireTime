// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Protocol;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

foreach (var (b, seconds) in new (byte, int)[] { (0x2A,120), (0xAA,150), (0x3A,180), (0xBA,210), (0x4A,240), (0xCA,270), (0x5A,300) })
    Check(Lv470Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.PreparationSeconds == seconds && c.Mode == LaneMode.OneAttack, $"Preparation {b:X2}");

foreach (var (b, mode) in new (byte, LaneMode)[] { (0x51,LaneMode.OneLane),(0x52,LaneMode.TwoLanes),(0x53,LaneMode.ThreeLanes),(0x54,LaneMode.FourLanes),(0x5A,LaneMode.OneAttack),(0x5C,LaneMode.TwoAttacks) })
    Check(Lv470Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.Mode == mode && c.PreparationSeconds == 300, $"Mode {b:X2}");

foreach (var (bytes, result) in new (byte[], AttackResult)[]
{
    ([0xBA, 0, 0, 0x40, 0x73], new(1, AttackSide.Left, 4073)),
    ([0xBA, 0, 0, 0x12, 0x03], new(1, AttackSide.Left, 1203)),
    ([0xBA, 1, 0, 0x68, 0x08], new(1, AttackSide.Right, 6808)),
    ([0xBA, 2, 1, 0x28, 0x14], new(1, null, 12814)),
    ([0xBA, 2, 0, 0x52, 0x10], new(1, null, 5210)),
    ([0xBA, 3, 0, 0x34, 0x71], new(2, AttackSide.Left, 3471)),
    ([0xBA, 5, 0, 0x68, 0x48], new(2, null, 6848)),
    ([0xBA, 4, 0, 0x18, 0x50], new(2, AttackSide.Right, 1850)),
    ([0xBA, 5, 0, 0x58, 0x44], new(2, null, 5844))
})
    Check(Lv470Decoder.TryDecodeOneAttackResult(bytes, LaneMode.OneAttack, out var decoded) && decoded == result, $"Observed result {Convert.ToHexString(bytes)}");
Check(!Lv470Decoder.TryDecodeOneAttackResult([0xBA,6,0,0x40,0x73], LaneMode.OneAttack, out _), "Unknown result ID");
Check(!Lv470Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x68,0x08], LaneMode.TwoAttacks, out _), "Legacy one-attack-only decoder remains restricted");
Check(!Lv470Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x6A,0x08], LaneMode.OneAttack, out _), "Invalid BCD");
Check(!Lv470Decoder.TryDecodeOneAttackResult([0xBA,1], LaneMode.OneAttack, out _), "Truncated result");
Check(!Lv470Decoder.TryDecodeConfiguration([0x5A,0xDA], out _), "5:30 not supported");
foreach (var (b, expected) in new (byte, TargetStatus)[]
{
    (0xD0, new(false, false, false, false)),
    (0xD1, new(true, false, false, false)),
    (0xD2, new(false, true, false, false)),
    (0xD3, new(true, true, false, false)),
    (0xD4, new(false, false, true, false)),
    (0xD8, new(false, false, false, true)),
    (0xDC, new(false, false, true, true)),
    (0xDF, new(true, true, true, true))
})
    Check(Lv470Decoder.TryDecodeTargetStatus(b, out var status) && status == expected, $"Observed target {b:X2}");
for (byte b = 0xD0; b <= 0xDF; b++)
    Check(Lv470Decoder.TryDecodeTargetStatus(b, out var status) &&
        status == new TargetStatus((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0),
        $"Target mask {b:X2}");
Check(!Lv470Decoder.TryDecodeTargetStatus(0xCF, out _) &&
    !Lv470Decoder.TryDecodeTargetStatus(0xE0, out _), "Outside target mask");
Check(Lv470Decoder.DecodeSwitchingTargets(0xA1) == false && Lv470Decoder.DecodeSwitchingTargets(0xA2) == true, "Target polarity");
Check(Lv470Decoder.DecodeTargetTime(0xAC) == false && Lv470Decoder.DecodeTargetTime(0xAE) == true && Lv470Decoder.DecodeTargetTime(0xFF) == null && Lv470Decoder.DecodeTargetTime(0xF4) == null && Lv470Decoder.DecodeTargetTime(0xF2) == null, "Target time / unknown");
Check(Lv470Decoder.DecodeTargetLedCount(0xAD) == 2 && Lv470Decoder.DecodeTargetLedCount(0xAF) == 4 &&
    Lv470Decoder.DecodeTargetLedCount(0xA3) is null, "Observed target LED count");
Check(Lv470Decoder.DecodeFinalTimeFlashes(0xA3) == false && Lv470Decoder.DecodeFinalTimeFlashes(0xA4) == true &&
    Lv470Decoder.DecodeFinalTimeFlashes(0xA5) is null, "Observed final-time flash setting");
Check(Lv470Decoder.DecodeInfoDisplay(0xA6) == InfoDisplayMode.SideAndOverall &&
    Lv470Decoder.DecodeInfoDisplay(0xA7) == InfoDisplayMode.SidesOnly &&
    Lv470Decoder.DecodeInfoDisplay(0xA8) is null, "Observed external display labels");
Check(Lv470Decoder.DecodeBottomRowTime(0xA8) == false && Lv470Decoder.DecodeBottomRowTime(0xA9) == true &&
    Lv470Decoder.DecodeBottomRowTime(0xAA) is null, "Observed external bottom-row time");
foreach (byte[] observed in new byte[][]
{
    [0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA6,0xA9],
    [0x5A,0x2A,0xA1,0xAE,0xAF,0xA3,0xA6,0xA9],
    [0x5A,0x2A,0xA1,0xAE,0xAD,0xA4,0xA6,0xA9],
    [0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA7,0xA9],
    [0x5A,0x2A,0xA1,0xAE,0xAD,0xA4,0xA7,0xA9],
    [0x5A,0x2A,0xA2,0xFF,0xAD,0xA3,0xA7,0xA9],
    [0x5A,0x2A,0xA1,0xF2,0xAD,0xA3,0xA7,0xA9],
    [0x5A,0x2A,0xA1,0xAC,0xAD,0xA3,0xA7,0xA9],
    [0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA6,0xA8]
})
    for (int split = 0; split <= observed.Length; split++)
    {
        var parser = new Lv470StreamDecoder();
        var frames = parser.Feed(observed.AsSpan(0, split)).Concat(parser.Feed(observed.AsSpan(split))).ToArray();
        Check(frames.Length == 1 && frames[0].Kind == Lv470FrameKind.Configuration &&
            frames[0].Bytes.SequenceEqual(observed), "Observed configuration variant at any split");
    }
Check(Lv470Decoder.DecodeTargetTime(0xA1, 0xF4) == true &&
    Lv470Decoder.DecodeTargetTime(0xA2, 0xFF) == true &&
    Lv470Decoder.DecodeTargetTime(0xA1, 0xD4) == false &&
    Lv470Decoder.DecodeTargetTime(0xA2, 0xDF) == false &&
    Lv470Decoder.DecodeTargetTime(0xA2, 0xD4) is null,
    "Decode exact observed switch-target transition pairs");
Check(!Lv470StreamDecoder.IsConfiguration(Convert.FromHexString("5A5AA2D4ADA3A6A9")),
    "Reject unobserved D4 pairing");
// Cross-combinations are software coverage, not additional hardware captures.
foreach (byte led in new byte[] { 0xAD, 0xAF })
foreach (byte flash in new byte[] { 0xA3, 0xA4 })
foreach (byte info in new byte[] { 0xA6, 0xA7 })
foreach (byte bottom in new byte[] { 0xA8, 0xA9 })
    Check(Lv470StreamDecoder.IsConfiguration([0x5A,0x2A,0xA1,0xAE,led,flash,info,bottom]), "Valid setting combination");
Check(!Lv470StreamDecoder.IsConfiguration([0x5A,0x2A,0xA1,0xAE,0xAF,0xA6,0xA4,0xA9]),
    "Reject values in wrong configuration positions");
Check(!Lv470StreamDecoder.IsConfiguration([0x5A,0x2A,0xA1,0xF3,0xAD,0xA3,0xA7,0xA9]),
    "Do not generalize observed F2/F4/FF to other F values");
Check(Lv470Decoder.TryDecodeAttackResult(Convert.FromHexString("BA05014597"), LaneMode.TwoAttacks, out var twoAttack) &&
    twoAttack == new AttackResult(2, null, 14597), "Two-attack final result");
Check(Lv470Decoder.TryDecodeRelayResult(Convert.FromHexString("BA09001562"), LaneMode.FourLanes, out var fourthLane) &&
    fourthLane == new RelayResult(4, 1562), "Fourth relay lane");
Check(!Lv470Decoder.TryDecodeRelayResult(Convert.FromHexString("BA09001562"), LaneMode.ThreeLanes, out _),
    "Reject inactive relay lane");
Check(!Lv470Decoder.IsResult(Convert.FromHexString("BA06002A44"), LaneMode.OneLane), "Reject invalid BCD in relay mode");
Console.WriteLine("All LCD466/4 protocol checks passed.");

