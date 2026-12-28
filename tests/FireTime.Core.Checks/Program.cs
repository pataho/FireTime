using FireTime.Core;
using FireTime.Protocol;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

var session = new DemoSession();
Check(session.Configuration is { Mode: LaneMode.OneAttack, PreparationSeconds: 180 }, "Initial configuration");
Check(session.Targets is { L1Error: false, P1Error: false }, "Initial targets");
session.Apply([0x55]);
Check(session.Phase == AttemptPhase.Preparation, "Preparation");
session.Apply([0xAB]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.RightMilliseconds == 6808 && session.LeftMilliseconds is null && session.History.Count == 0, "Partial attempt");
Check(!session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "No overall result before both currents finish");
session.Apply([0xAA]);
Check(session.Phase == AttemptPhase.Ready && session.RightMilliseconds is null && session.History.Count == 0, "Interrupted attempt");
session.Apply([0xAB]);
session.Apply([0xBA, 2, 1, 0x28, 0x14]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.Phase == AttemptPhase.Complete && session.History.Count == 1, "Complete attempt");
Check(session.History[0] is { LeftMilliseconds: 12814, RightMilliseconds: 6808, ResultMilliseconds: 12814 }, "Authoritative BCD and overall result");
Check(session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "Slower left current is the result regardless of arrival order");
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.History.Count == 1, "No duplicate completion");
session.Apply([0xD3]);
Check(session.Targets is { L1Error: true, P1Error: true }, "Target failure");
session.Apply([0xAA]);
Check(session.History.Count == 1 && session.LeftMilliseconds is null, "Reset retains completed history");
Check(!session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "Reset clears result highlights");
session.Apply([0x5A, 0x54]);
session.Apply([0xAB]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.RightMilliseconds is null && session.History.Count == 1, "Unsupported mode not mapped");
Check(!session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "Unsupported mode never highlights");
var reversed = new DemoSession();
reversed.Apply([0xAB]);
reversed.Apply([0xBA, 2, 0, 0x68, 0x08]);
reversed.Apply([0xBA, 1, 1, 0x28, 0x14]);
Check(!reversed.IsResultSide(AttackSide.Left) && reversed.IsResultSide(AttackSide.Right), "Slower right current is the result");
var tied = new DemoSession();
tied.Apply([0xAB]);
tied.Apply([0xBA, 1, 0, 0x68, 0x08]);
tied.Apply([0xBA, 2, 0, 0x68, 0x08]);
Check(tied.IsResultSide(AttackSide.Left) && tied.IsResultSide(AttackSide.Right), "Equal results highlight both");
var clock = new ManualClock();
var timed = new DemoSession(clock);
Check(timed.GetTimingSnapshot() == default, "Ready has no estimate");
timed.Apply([0x55]);
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 180, "Preparation starts at configured duration");
clock.Advance(1001);
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 179, "Countdown rounds up");
clock.Advance(180000);
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 0 && timed.Phase == AttemptPhase.Preparation && timed.History.Count == 0, "Countdown expiration does not invent a start");
timed.Apply([0xAB]);
Check(timed.GetTimingSnapshot() is { ElapsedMilliseconds: 0, StartHighlight: true }, "Start highlight");
clock.Advance(1199);
Check(timed.GetTimingSnapshot().StartHighlight, "Highlight before expiry");
clock.Advance(1);
Check(timed.GetTimingSnapshot() is { ElapsedMilliseconds: 1200, StartHighlight: false }, "Highlight expires");
clock.Advance(5608);
timed.Apply([0xBA, 1, 0, 0x68, 0x08]);
clock.Advance(400);
Check(timed.RightMilliseconds == 6808 && timed.LeftMilliseconds is null && timed.GetTimingSnapshot().ElapsedMilliseconds == 7208 && timed.History.Count == 0, "Captured PP frozen while LP estimate continues");
timed.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(timed.GetTimingSnapshot() == default && timed.History[0] is { LeftMilliseconds: 12814, RightMilliseconds: 6808 }, "Captured results override estimates regardless of PC time");
timed.Apply([0xAA]);
Check(timed.GetTimingSnapshot() == default && timed.LeftMilliseconds is null, "Reset clears estimates and results");
timed.Apply([0x55]);
timed.Apply([0xAA]);
Check(timed.GetTimingSnapshot() == default, "Reset cancels countdown");
Console.WriteLine("All FireTime session checks passed.");

sealed class ManualClock : TimeProvider
{
    private long timestamp;
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => timestamp;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(timestamp);
    public void Advance(long milliseconds) => timestamp += milliseconds;
}
