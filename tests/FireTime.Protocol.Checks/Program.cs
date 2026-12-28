using FireTime.Protocol;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

foreach (var (b, seconds) in new (byte, int)[] { (0x2A,120), (0xAA,150), (0x3A,180), (0xBA,210), (0x4A,240), (0xCA,270), (0x5A,300) })
    Check(Lcd466Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.PreparationSeconds == seconds && c.Mode == LaneMode.OneAttack, $"Preparation {b:X2}");

foreach (var (b, mode) in new (byte, LaneMode)[] { (0x51,LaneMode.OneLane),(0x52,LaneMode.TwoLanes),(0x53,LaneMode.ThreeLanes),(0x54,LaneMode.FourLanes),(0x5A,LaneMode.OneAttack),(0x5C,LaneMode.TwoAttacks) })
    Check(Lcd466Decoder.TryDecodeConfiguration([0x5A,b], out var c) && c.Mode == mode && c.PreparationSeconds == 300, $"Mode {b:X2}");

Check(Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x68,0x08], LaneMode.OneAttack, out var pp) && pp == new AttackResult(AttackSide.Right,6808), "PP");
Check(Lcd466Decoder.TryDecodeOneAttackResult([0xBA,2,1,0x28,0x14], LaneMode.OneAttack, out var lp) && lp == new AttackResult(AttackSide.Left,12814), "LP");
Check(Lcd466Decoder.TryDecodeOneAttackResult([0xBA,0,0,0x40,0x73], LaneMode.OneAttack, out var firstLeft) && firstLeft == new AttackResult(AttackSide.Left,4073), "Observed first LP");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,4,0,0x40,0x73], LaneMode.OneAttack, out _), "Unknown result ID");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x68,0x08], LaneMode.TwoAttacks, out _), "Unverified mode");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1,0,0x6A,0x08], LaneMode.OneAttack, out _), "Invalid BCD");
Check(!Lcd466Decoder.TryDecodeOneAttackResult([0xBA,1], LaneMode.OneAttack, out _), "Truncated result");
Check(!Lcd466Decoder.TryDecodeConfiguration([0x5A,0xDA], out _), "5:30 not supported");
for (byte b = 0xD0; b <= 0xD3; b++)
    Check(Lcd466Decoder.TryDecodeTargetStatus(b, out var status) && status.L1Error == ((b & 1) != 0) && status.P1Error == ((b & 2) != 0), $"Target {b:X2}");
Check(!Lcd466Decoder.TryDecodeTargetStatus(0xD4, out _), "Unknown target bits");
Check(Lcd466Decoder.DecodeSwitchingTargets(0xA1) == false && Lcd466Decoder.DecodeSwitchingTargets(0xA2) == true, "Target polarity");
Check(Lcd466Decoder.DecodeTargetTime(0xAC) == false && Lcd466Decoder.DecodeTargetTime(0xAE) == true && Lcd466Decoder.DecodeTargetTime(0xFF) == null && Lcd466Decoder.DecodeTargetTime(0xF4) == null, "Target time / unknown");
Console.WriteLine("All LCD466/4 protocol checks passed.");
