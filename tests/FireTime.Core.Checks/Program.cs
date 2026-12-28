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
session.Apply([0xAA]);
Check(session.Phase == AttemptPhase.Ready && session.RightMilliseconds is null && session.History.Count == 0, "Interrupted attempt");
session.Apply([0xAB]);
session.Apply([0xBA, 2, 1, 0x28, 0x14]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.Phase == AttemptPhase.Complete && session.History.Count == 1, "Complete attempt");
Check(session.History[0] is { LeftMilliseconds: 12814, RightMilliseconds: 6808 }, "Authoritative BCD");
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.History.Count == 1, "No duplicate completion");
session.Apply([0xD3]);
Check(session.Targets is { L1Error: true, P1Error: true }, "Target failure");
session.Apply([0xAA]);
Check(session.History.Count == 1 && session.LeftMilliseconds is null, "Reset retains completed history");
session.Apply([0x5A, 0x54]);
session.Apply([0xAB]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.RightMilliseconds is null && session.History.Count == 1, "Unsupported mode not mapped");
Console.WriteLine("All FireTime session checks passed.");
