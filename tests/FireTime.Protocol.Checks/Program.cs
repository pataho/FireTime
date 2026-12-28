using FireTime.Protocol;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

foreach (var (b, seconds) in new (byte, int)[] { (0x2A,120), (0xAA,150), (0x3A,180), (0xBA,210), (0x4A,240), (0xCA,270), (0x5A,300) })
    Check(Lcd466Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.PreparationSeconds == seconds && c.Mode == LaneMode.OneAttack, $"Preparation {b:X2}");

foreach (var (b, mode) in new (byte, LaneMode)[] { (0x51,LaneMode.OneLane),(0x52,LaneMode.TwoLanes),(0x53,LaneMode.ThreeLanes),(0x54,LaneMode.FourLanes),(0x5A,LaneMode.OneAttack),(0x5C,LaneMode.TwoAttacks) })
    Check(Lcd466Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.Mode == mode && c.PreparationSeconds == 300, $"Mode {b:X2}");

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
    Check(Lcd466Decoder.TryDecodeOneAttackResult(bytes, LaneMode.OneAttack, out var decoded) && decoded == result, $"Observed result {Convert.ToHexString(bytes)}");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,6,0,0x40,0x73], LaneMode.OneAttack, out _), "Unknown result ID");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x68,0x08], LaneMode.TwoAttacks, out _), "Unverified mode");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x6A,0x08], LaneMode.OneAttack, out _), "Invalid BCD");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1], LaneMode.OneAttack, out _), "Truncated result");
Check(!Lcd466Decoder.TryDecodeConfiguration([0x5A,0xDA], out _), "5:30 not supported");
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
    Check(Lcd466Decoder.TryDecodeTargetStatus(b, out var status) && status == expected, $"Observed target {b:X2}");
for (byte b = 0xD0; b <= 0xDF; b++)
    Check(Lcd466Decoder.TryDecodeTargetStatus(b, out var status) &&
        status == new TargetStatus((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0),
        $"Target mask {b:X2}");
Check(!Lcd466Decoder.TryDecodeTargetStatus(0xCF, out _) &&
    !Lcd466Decoder.TryDecodeTargetStatus(0xE0, out _), "Outside target mask");
Check(Lcd466Decoder.DecodeSwitchingTargets(0xA1) == false && Lcd466Decoder.DecodeSwitchingTargets(0xA2) == true, "Target polarity");
Check(Lcd466Decoder.DecodeTargetTime(0xAC) == false && Lcd466Decoder.DecodeTargetTime(0xAE) == true && Lcd466Decoder.DecodeTargetTime(0xFF) == null && Lcd466Decoder.DecodeTargetTime(0xF4) == null, "Target time / unknown");
Console.WriteLine("All LCD466/4 protocol checks passed.");
