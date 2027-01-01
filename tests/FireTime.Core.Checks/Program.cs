// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Core;
using FireTime.Protocol;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

var session = new DemoSession();
Check(session.Configuration is { Mode: LaneMode.OneAttack, PreparationSeconds: 180 }, "Initial configuration");
Check(session.Targets is { L1Error: false, P1Error: false, L2Error: false, P2Error: false }, "Initial targets");
session.Apply([0x55]);
Check(session.Phase == AttemptPhase.Preparation, "Preparation");
session.Apply([0xAB]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.RightMilliseconds == 6808 && session.LeftMilliseconds is null && session.History.Count == 0, "Partial attempt");
Check(!session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "No overall result before both currents finish");
session.Apply([0xAA]);
Check(session.Phase == AttemptPhase.Ready && session.RightMilliseconds is null && session.History.Count == 0, "Interrupted attempt");
session.Apply([0xAB]);
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
session.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(session.Phase == AttemptPhase.Complete && session.History.Count == 1, "Complete attempt");
Check(session.History[0] is { LeftMilliseconds: 12814, RightMilliseconds: 6808, ResultMilliseconds: 12814 }, "Authoritative BCD and overall result");
Check(session.IsResultSide(AttackSide.Left) && !session.IsResultSide(AttackSide.Right), "Slower left current is the result regardless of arrival order");
session.Apply([0xBA, 1, 0, 0x68, 0x08]);
Check(session.History.Count == 1, "No duplicate completion");
session.Apply([0xD3]);
Check(session.Targets is { L1Error: true, P1Error: true, L2Error: false, P2Error: false }, "Target failure");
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
reversed.Apply([0xBA, 0, 0, 0x40, 0x73]);
reversed.Apply([0xBA, 2, 1, 0x28, 0x14]);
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
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 179, "Preparation starts at duration minus one second");
clock.Advance(999);
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 179, "First countdown second");
clock.Advance(1);
Check(timed.GetTimingSnapshot().PreparationRemainingSeconds == 178, "Countdown second boundary");
clock.Advance(148000);
Check(timed.GetTimingSnapshot() is { PreparationRemainingSeconds: 30, PreparationEndingSoon: false }, "No preparation warning at exactly 30 seconds");
clock.Advance(1000);
Check(timed.GetTimingSnapshot() is { PreparationRemainingSeconds: 29, PreparationEndingSoon: true }, "Preparation warning begins at 29 seconds");
clock.Advance(29000);
Check(timed.GetTimingSnapshot() is { PreparationRemainingSeconds: 0, PreparationEndingSoon: true } && timed.Phase == AttemptPhase.Preparation && timed.History.Count == 0, "Countdown expiration keeps warning without inventing a start");
timed.Apply([0xAB]);
Check(timed.GetTimingSnapshot() is { ElapsedMilliseconds: 0, StartHighlight: true, PreparationEndingSoon: false }, "Start highlight clears preparation warning");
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
clock.Advance(150000);
Check(timed.GetTimingSnapshot().PreparationEndingSoon, "Warning is active before reset");
timed.Apply([0xAA]);
Check(timed.GetTimingSnapshot() == default && !timed.GetTimingSnapshot().PreparationEndingSoon, "Reset cancels countdown and warning");
// The same capture can arrive in any partition of the serial read buffer.
byte[] startup = [0x5A, 0x3A, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xD0];
byte[] attemptBytes = [0xAB, 0xBA, 1, 0, 0x68, 0x08, 0xBA, 2, 1, 0x28, 0x14];
byte[] capture = [.. startup, .. attemptBytes];
for (int split = 0; split <= capture.Length; split++)
{
    var parser = new Lv470ProtocolDecoder();
    var live = new TimingSession(false);
    Check(live.Configuration is null && live.Connection == DeviceConnection.Disconnected, "Live mode does not start with simulated settings");
    live.BeginConnection();
    live.PortOpened();
    live.Receive(parser.Feed(capture.AsSpan(0, split)));
    live.Receive(parser.Feed(capture.AsSpan(split)));
    Check(live.Connection == DeviceConnection.Connected && live.Configuration is { Mode: LaneMode.OneAttack, PreparationSeconds: 180 }, "Startup sync at any split");
    Check(live.History.Count == 1 && live.History[0].ResultMilliseconds == 12814 && live.IsResultSide(AttackSide.Left), "Live authoritative result");
    live.Disconnect();
    Check(live.Connection == DeviceConnection.Disconnected && live.Configuration is null && live.GetTimingSnapshot() == default && live.LeftMilliseconds is null && live.History.Count == 1, "Disconnect clears stale state but retains history");
}
// Replay exact L1-first frame at every serial read boundary.
byte[] leftFirstCapture = [.. startup, 0xAB, 0xBA, 0, 0, 0x40, 0x73];
for (int split = 0; split <= leftFirstCapture.Length; split++)
{
    var parser = new Lv470ProtocolDecoder();
    var live = new TimingSession(false);
    live.BeginConnection();
    live.PortOpened();
    live.Receive(parser.Feed(leftFirstCapture.AsSpan(0, split)));
    live.Receive(parser.Feed(leftFirstCapture.AsSpan(split)));
    Check(live.Connection == DeviceConnection.Connected && live.Phase == AttemptPhase.Running && live.LeftMilliseconds == 4073 && live.RightMilliseconds is null && live.History.Count == 0, "L1-first frame at any split");
}
// Exact observed pairs: both physical lanes and both first-side orders.
foreach (var (first, final, lane, left, right, side) in new (byte[], byte[], int, int, int, AttackSide)[]
{
    ([0xBA, 1, 0, 0x68, 0x08], [0xBA, 2, 1, 0x28, 0x14], 1, 12814, 6808, AttackSide.Left),
    ([0xBA, 0, 0, 0x12, 0x03], [0xBA, 2, 0, 0x52, 0x10], 1, 1203, 5210, AttackSide.Right),
    ([0xBA, 3, 0, 0x34, 0x71], [0xBA, 5, 0, 0x68, 0x48], 2, 3471, 6848, AttackSide.Right),
    ([0xBA, 4, 0, 0x18, 0x50], [0xBA, 5, 0, 0x58, 0x44], 2, 5844, 1850, AttackSide.Left)
})
{
    byte[] bytes = [.. startup, 0xAB, .. first, .. final];
    for (int split = 0; split <= bytes.Length; split++)
    {
        var parser = new Lv470ProtocolDecoder();
        var live = new TimingSession(false);
        live.BeginConnection();
        live.PortOpened();
        live.Receive(parser.Feed(bytes.AsSpan(0, split)));
        live.Receive(parser.Feed(bytes.AsSpan(split)));
        Check(live.Connection == DeviceConnection.Connected && live.ActiveLane == lane && live.Phase == AttemptPhase.Complete, "Selected lane completes");
        Check(live.LeftMilliseconds == left && live.RightMilliseconds == right && live.History.Count == 1 && live.History[0].Lane == lane && live.IsResultSide(side), "Exact pair and result side");
        live.Receive(parser.Feed(final));
        Check(live.History.Count == 1, "Duplicate final cannot add history");
        live.Receive(parser.Feed([0xAA]));
        Check(live.ActiveLane is null && live.LeftMilliseconds is null && live.RightMilliseconds is null, "Reset clears selected lane");
    }
}
var laneSelection = new DemoSession();
laneSelection.Apply([0xAB]);
laneSelection.Apply([0xBA, 3, 0, 0x34, 0x71]);
laneSelection.Apply([0xBA, 3, 0, 0x34, 0x71]);
laneSelection.Apply([0xBA, 1, 0, 0x40, 0x00]);
laneSelection.Apply([0xBA, 2, 0, 0x50, 0x00]);
Check(laneSelection.ActiveLane == 2 && laneSelection.LeftMilliseconds == 3471 && laneSelection.RightMilliseconds is null && laneSelection.Phase == AttemptPhase.Running, "Duplicate and foreign lane cannot finish selected lane");
laneSelection.Apply([0xBA, 5, 0, 0x68, 0x48]);
Check(laneSelection.History.Count == 1 && laneSelection.History[0].Lane == 2, "Selected lane final completes");
laneSelection.Apply([0xAB]);
laneSelection.Apply([0xBA, 5, 0, 0x58, 0x44]);
Check(laneSelection.Phase == AttemptPhase.DataError && laneSelection.History.Count == 1 && laneSelection.ActiveLane is null, "Final without first never guesses side");
laneSelection.Apply([0xAB]);
laneSelection.Apply([0xBA, 4, 0, 0x18, 0x50]);
laneSelection.Apply([0xBA, 5, 0, 0x10, 0x00]);
Check(laneSelection.Phase == AttemptPhase.DataError && laneSelection.History.Count == 1, "Final earlier than first is inconsistent");
laneSelection.Apply([0xAB]);
laneSelection.Apply([0xBA, 4, 0, 0x18, 0x50]);
laneSelection.Apply([0xBA, 3, 0, 0x34, 0x71]);
Check(laneSelection.Phase == AttemptPhase.DataError && laneSelection.History.Count == 1, "Conflicting first side cannot complete");
// Every target mask must reach the live session on the observed one-attack mode.
var targetParser = new Lv470ProtocolDecoder();
var targetSession = new TimingSession(false);
targetSession.BeginConnection();
targetSession.PortOpened();
targetSession.Receive(targetParser.Feed(startup));
for (byte b = 0xD0; b <= 0xDF; b++)
{
    targetSession.Receive(targetParser.Feed([b]));
    Check(targetSession.Targets == new TargetStatus((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0) &&
        targetSession.Connection == DeviceConnection.Connected && targetSession.Phase == AttemptPhase.Ready, $"Live target mask {b:X2}");
}
Check(targetSession.Events[^1].Description.Contains("L1, P1, L2, P2"), "Diagnostics names all failed targets");
targetSession.Receive(targetParser.Feed([0xD0]));
Check(targetSession.Targets == new TargetStatus(false, false, false, false), "All targets restored");
var decoder = new Lv470ProtocolDecoder();
var liveClock = new ManualClock();
var sync = new TimingSession(false, liveClock);
sync.BeginConnection();
sync.PortOpened();
sync.Receive(decoder.Feed([0xAB, 0xAA, 0xD0]));
Check(sync.Connection == DeviceConnection.WaitingForConfiguration && sync.Phase == AttemptPhase.Unknown && sync.Targets is null, "Traffic alone cannot declare device connected");
sync.Receive(decoder.Feed([0x5A, 0xAA, 0xA1]));
Check(sync.Connection == DeviceConnection.WaitingForConfiguration, "Partial config does not synchronize");
sync.Receive(decoder.Feed([0xAE, 0xAD, 0xA3, 0xA6, 0xA9]));
Check(sync.Connection == DeviceConnection.Connected && sync.Configuration?.PreparationSeconds == 150 && sync.Phase == AttemptPhase.Unknown, "AA inside configuration is not reset");
sync.Receive(decoder.Feed([0x5A, 0xBA, 0xA2, 0xFF, 0xAD, 0xA3, 0xA6, 0xA9]));
Check(sync.Configuration?.PreparationSeconds == 210 && sync.SwitchingTargets == true && sync.TargetTime == true, "BA config payload; observed A2/FF target time enabled");
sync.Receive(decoder.Feed([0x5A, 0x5A, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xD0, 0x55]));
Check(sync.Configuration?.PreparationSeconds == 300 && sync.GetTimingSnapshot().PreparationRemainingSeconds == 299, "5A configuration payload; five-minute preparation starts at 4:59");
liveClock.Advance(298999);
Check(sync.GetTimingSnapshot().PreparationRemainingSeconds == 1, "Last nonzero second");
liveClock.Advance(1);
Check(sync.GetTimingSnapshot().PreparationRemainingSeconds == 0 && sync.Phase == AttemptPhase.Preparation, "Zero for final second");
liveClock.Advance(1000);
Check(sync.GetTimingSnapshot().PreparationRemainingSeconds == 0 && sync.Phase == AttemptPhase.Preparation, "No synthetic reset at zero");
sync.Receive(decoder.Feed([0xAA]));
Check(sync.Phase == AttemptPhase.Ready && sync.History.Count == 0, "Observed five-minute expiry AA resets preparation without result");
sync.Receive(decoder.Feed([0xAB, 0xBA, 1, 0]));
sync.Receive(decoder.FlushGap());
Check(sync.Connection == DeviceConnection.Connected && sync.Configuration?.PreparationSeconds == 300 && sync.Phase == AttemptPhase.DataError && sync.History.Count == 0 && sync.GetTimingSnapshot() == default, "Truncated result marks attempt, not connection");
sync.Receive(decoder.Feed([0xAA, 0xAB, 0xBA, 0, 0, 0x40, 0x73]));
Check(sync.Connection == DeviceConnection.Connected && sync.Phase == AttemptPhase.Running && sync.LeftMilliseconds == 4073 && sync.RightMilliseconds is null && sync.History.Count == 0, "Observed L1-first capture preserves connection");
sync.Receive(decoder.Feed([0xBA, 1, 0, 0x6A, 0x08]));
Check(sync.Connection == DeviceConnection.Connected && sync.Phase == AttemptPhase.DataError && sync.LeftMilliseconds == 4073 && sync.History.Count == 0 && !sync.IsResultSide(AttackSide.Left), "Invalid BCD cannot complete attempt");
sync.Receive(decoder.FlushGap());
sync.Receive(decoder.Feed([0xBA, 1, 0, 0x68, 0x08]));
Check(sync.Phase == AttemptPhase.DataError && sync.History.Count == 0, "Bad attempt cannot recover as a completed result");
sync.Receive(decoder.Feed([0xAA]));
Check(sync.Phase == AttemptPhase.Ready && sync.Connection == DeviceConnection.Connected, "Reset recovers from malformed result without power cycle");
sync.Receive(decoder.Feed([0x5A, 0xDA, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9]));
Check(sync.Connection == DeviceConnection.WaitingForConfiguration && sync.Configuration is null, "Invalid configuration still invalidates synchronization");
sync.Receive(decoder.FlushGap());
sync.Receive(decoder.Feed(startup));
sync.Receive(decoder.Feed([0x5A, 0x54, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAB, 0xBA, 1, 0xAA, 0xAB, 0x55, 0xD0]));
sync.Receive(decoder.FlushGap());
Check(sync.Configuration?.Mode == LaneMode.FourLanes && sync.History.Count == 0 && sync.Phase == AttemptPhase.DataError && sync.Targets is null, "Invalid multi-lane result payload cannot synthesize reset/start/target events");
sync.Receive(decoder.Feed([0xAA]));
Check(sync.Phase == AttemptPhase.Ready, "Parser recovers after silent interval");
sync.Disconnect("test fault");
Check(sync.Connection == DeviceConnection.Faulted && sync.Configuration is null && sync.ConnectionError is not null, "Failure clears settings");
// Observed switching-target toggle and subsequent target-time recovery.
var anomalyParser = new Lv470ProtocolDecoder();
var anomalySession = new TimingSession(false);
anomalySession.BeginConnection();
anomalySession.PortOpened();
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA7,0xA9]));
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA2,0xFF,0xAD,0xA3,0xA7,0xA9]));
Check(anomalySession.Connection == DeviceConnection.Connected && anomalySession.SwitchingTargets == true &&
    anomalySession.TargetTime == true && anomalySession.TargetTimeAnomaly is null &&
    anomalySession.UnknownCommunicationHex is null,
    "Observed A2/FF is decoded without a warning");
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xF2,0xAD,0xA3,0xA7,0xA9]));
Check(anomalySession.Connection == DeviceConnection.Connected && anomalySession.SwitchingTargets == false &&
    anomalySession.TargetTime is null && anomalySession.TargetTimeAnomaly == 0xF2 &&
    anomalySession.Events.Last().Description.Contains("0xF2") && anomalySession.InfoDisplay == InfoDisplayMode.SidesOnly &&
    anomalySession.TargetLedCount == 2 && anomalySession.FinalTimeFlashes == false && anomalySession.BottomRowTime == true,
    "Observed F2 does not invalidate other configuration and its meaning remains unknown");
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xF4,0xAD,0xA3,0xA7,0xA9]));
Check(anomalySession.Connection == DeviceConnection.Connected && anomalySession.TargetTime == true &&
    anomalySession.TargetTimeAnomaly is null,
    "Observed A1/F4 clears the previous anomaly");
// A valid measured attempt can still be completed and reset with an anomalous setting.
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xF2,0xAD,0xA3,0xA7,0xA9]));
anomalySession.Receive(anomalyParser.Feed([0xAB,0xBA,0x01,0x00,0x68,0x08,0xBA,0x02,0x01,0x28,0x14,0xAA]));
Check(anomalySession.History.Count == 1 && anomalySession.History[0].ResultMilliseconds == 12814 &&
    anomalySession.Phase == AttemptPhase.Ready && anomalySession.TargetTimeAnomaly == 0xF2,
    "Anomalous target-time setting does not block measured results and persists through reset");
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xAC,0xAD,0xA3,0xA7,0xA9]));
Check(anomalySession.Connection == DeviceConnection.Connected && anomalySession.TargetTime == false && anomalySession.TargetTimeAnomaly is null,
    "Explicit target-time No restores known AC and clears warning");
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA7,0xA9]));
Check(anomalySession.Connection == DeviceConnection.Connected && anomalySession.TargetTime == true && anomalySession.TargetTimeAnomaly is null,
    "Explicit target-time Yes restores known AE and clears warning");
anomalySession.Receive(anomalyParser.Feed([0x5A,0x2A,0xA2,0xFF,0xAD,0xA3,0xA7,0xA9]));
anomalySession.Disconnect();
Check(anomalySession.TargetTimeAnomaly is null && anomalySession.TargetTime is null && anomalySession.History.Count == 1,
    "Disconnect clears anomaly without losing results");
// Exact observed menu-transition pairs, including disabled target time.
foreach (var (hex, enabled) in new (string, bool)[]
{
    ("5A5AA1F4ADA3A6A9", true), ("5A5AA2FFADA3A6A9", true),
    ("5A5AA1D4ADA3A6A9", false), ("5A5AA2DFADA3A6A9", false)
})
{
    var bytes = Convert.FromHexString(hex);
    for (int split = 0; split <= bytes.Length; split++)
    {
        var parser = new Lv470ProtocolDecoder();
        var live = new TimingSession(false);
        live.BeginConnection();
        live.PortOpened();
        live.Receive(parser.Feed(bytes.AsSpan(0, split)));
        live.Receive(parser.Feed(bytes.AsSpan(split)));
        Check(live.Connection == DeviceConnection.Connected && live.TargetTime == enabled &&
            live.TargetTimeAnomaly is null && live.UnknownCommunicationHex is null,
            "Observed configuration transition " + hex);
    }
}
// Observed menu toggles from LV 4.70 with the external display disconnected.
var settingsParser = new Lv470ProtocolDecoder();
var settingsSession = new TimingSession(false);
settingsSession.BeginConnection();
settingsSession.PortOpened();
byte[] baselineSettings = [0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA6,0xA9];
settingsSession.Receive(settingsParser.Feed(baselineSettings));
Check(settingsSession.TargetLedCount == 2 && settingsSession.FinalTimeFlashes == false &&
    settingsSession.InfoDisplay == InfoDisplayMode.SideAndOverall && settingsSession.BottomRowTime == true,
    "Decode baseline settings");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAF,0xA3,0xA6,0xA9]));
Check(settingsSession.Connection == DeviceConnection.Connected && settingsSession.TargetLedCount == 4, "Accept four LEDs");
settingsSession.Receive(settingsParser.Feed(baselineSettings));
Check(settingsSession.TargetLedCount == 2, "Return to two LEDs");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA4,0xA6,0xA9]));
Check(settingsSession.FinalTimeFlashes == true, "Accept flashing final time");
settingsSession.Receive(settingsParser.Feed(baselineSettings));
Check(settingsSession.FinalTimeFlashes == false, "Return to steady final time");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA7,0xA9]));
Check(settingsSession.Connection == DeviceConnection.Connected && settingsSession.InfoDisplay == InfoDisplayMode.SidesOnly,
    "A7 no longer loses synchronization");
// Repeated owner captures from the menu "Čas konec bliká" on LV 4.70.
Check(settingsSession.FinalTimeFlashes == false, "A3 means final-time flashing disabled");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA4,0xA7,0xA9]));
Check(settingsSession.Connection == DeviceConnection.Connected && settingsSession.FinalTimeFlashes == true &&
    settingsSession.InfoDisplay == InfoDisplayMode.SidesOnly && settingsSession.BottomRowTime == true,
    "A4 means final-time flashing enabled, other settings retained");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA7,0xA9]));
Check(settingsSession.FinalTimeFlashes == false && settingsSession.InfoDisplay == InfoDisplayMode.SidesOnly,
    "Return to A3 without changing display labels");
settingsSession.Receive(settingsParser.Feed([0xAB,0xBA,0x00,0x00,0x25,0x34,0xBA,0x02,0x00,0x50,0x55]));
Check(settingsSession.Phase == AttemptPhase.Complete && settingsSession.History.Count == 1 &&
    settingsSession.LeftMilliseconds == 2534 && settingsSession.RightMilliseconds == 5055 &&
    settingsSession.ExternalDisplayLabel(AttackSide.Left) == "L" &&
    settingsSession.ExternalDisplayLabel(AttackSide.Right) == "P", "Observed A7 attack retained and side labels");
settingsSession.Receive(settingsParser.Feed([0xAA]));
Check(settingsSession.InfoDisplay == InfoDisplayMode.SidesOnly && settingsSession.History.Count == 1,
    "Do not synthesize A6 on reset");
settingsSession.Receive(settingsParser.Feed(baselineSettings));
settingsSession.Receive(settingsParser.Feed([0xAB,0xBA,0x00,0x00,0x25,0x34,0xBA,0x02,0x00,0x50,0x55]));
Check(settingsSession.History.Count == 2 && settingsSession.ExternalDisplayLabel(AttackSide.Left) == "L" &&
    settingsSession.ExternalDisplayLabel(AttackSide.Right) == "C", "A6 final right-side label");
settingsSession.Receive(settingsParser.Feed([0xAA,0xAB,0xBA,0x01,0x00,0x25,0x34,0xBA,0x02,0x00,0x50,0x55]));
Check(settingsSession.ExternalDisplayLabel(AttackSide.Left) == "C" &&
    settingsSession.ExternalDisplayLabel(AttackSide.Right) == "P", "A6 final left-side label");
settingsSession.Receive(settingsParser.Feed([0x5A,0x2A,0xA1,0xAE,0xAD,0xA3,0xA6,0xA8]));
Check(settingsSession.BottomRowTime == false && settingsSession.ExternalDisplayLabel(AttackSide.Left) == "L",
    "Accept bottom-row setting without changing timing semantics");
settingsSession.Receive(settingsParser.Feed(baselineSettings));
Check(settingsSession.BottomRowTime == true, "Return to enabled bottom-row time");
settingsSession.Disconnect();
Check(settingsSession.TargetLedCount is null && settingsSession.FinalTimeFlashes is null &&
    settingsSession.InfoDisplay is null && settingsSession.BottomRowTime is null &&
    settingsSession.ExternalDisplayLabel(AttackSide.Left) is null && settingsSession.History.Count == 3,
    "Disconnect clears all device settings but keeps history");
// Local preferences never affect hardware connection state; test storage using a temporary path.
var prefDir = Path.Combine(Path.GetTempPath(), "firetime-check-" + Guid.NewGuid().ToString("N"));
var prefPath = Path.Combine(prefDir, "settings.json");
try
{
    var store = new AppPreferenceStore(prefPath);
    var initial = store.Load(out var loadError);
    Check(loadError is null && initial.PreferredPort is null && !initial.LightTheme &&
        initial.TimerVersion == "LV 4.70" && !initial.DiagnosticsEnabled && !initial.ShowAttemptLabel && initial.PreferredUpdateChannel is null && initial.Language == UiText.DefaultLanguage, "Default preferences");
    var configured = initial with
    {
        PreferredPort = "COM10", Language = UiText.EnglishLanguage, LightTheme = true, DiagnosticsEnabled = true, ShowAttemptLabel = true, PreferredUpdateChannel = UpdateChannel.PreRelease,
        MainWindow = new WindowPlacement(-1000, 100, 1280, 820, true),
        DisplayWindows = new() { ["Both"] = new(1920, 0, 850, 480), ["Left"] = new(300, 150, 500, 300) },
        DisplayOptions = new() { ["Both"] = new(ShowLabels: false, SideBySide: true), ["Left"] = new(HideFullscreenControls: true) }
    };
    Check(store.TrySave(configured, out var saveError) && saveError is null, "Save preferences");
    var restored = new AppPreferenceStore(prefPath).Load(out loadError);
    Check(loadError is null && restored.PreferredPort == "COM10" && restored.LightTheme &&
        restored.Language == UiText.EnglishLanguage && restored.DiagnosticsEnabled && restored.ShowAttemptLabel && restored.PreferredUpdateChannel == UpdateChannel.PreRelease && restored.MainWindow == configured.MainWindow &&
        restored.DisplayWindows.Count == 2 && restored.DisplayWindows["Both"] == configured.DisplayWindows["Both"] &&
        restored.DisplayOptions["Both"] == configured.DisplayOptions["Both"] && restored.DisplayOptions["Left"].HideFullscreenControls, "Preferences round-trip");
    Check(store.TrySave(configured with { PreferredPort = "/dev/ttyUSB0", LightTheme = false, PreferredUpdateChannel = UpdateChannel.Release }, out _), "Replace settings atomically");
    Check(new AppPreferenceStore(prefPath).Load(out _) is { PreferredPort: "/dev/ttyUSB0", PreferredUpdateChannel: UpdateChannel.Release }, "Updated settings");
    File.WriteAllText(prefPath, "{\"SchemaVersion\":1,\"PreferredPort\":\"COM10\"}");
    Check(new AppPreferenceStore(prefPath).Load(out loadError) is { PreferredPort: "COM10", PreferredUpdateChannel: null, ShowAttemptLabel: false, Language: UiText.DefaultLanguage } && loadError is null, "Legacy settings retain automatic channel default");
    Check(Directory.GetFiles(prefDir).Length == 1, "No temporary files left behind");
    var sanitized = (configured with
    {
        TimerVersion = "unknown", PreferredPort = "\n", PreferredUpdateChannel = (UpdateChannel)99, MainWindow = new(0, 0, -1, 0),
        DisplayWindows = new() { ["Invalid"] = new(0,0,500,500), ["Right"] = new(0,0,500,500) },
        DisplayOptions = new() { ["Invalid"] = new(), ["Right"] = new(SideBySide: true) }
    }).Normalize();
    Check(sanitized.TimerVersion == "unknown" && sanitized.TimerProfile is null && sanitized.PreferredPort is null &&
        sanitized.PreferredUpdateChannel is null && sanitized.MainWindow is null && sanitized.DisplayWindows.Count == 1 &&
        sanitized.DisplayWindows.ContainsKey("Right") && sanitized.DisplayOptions.Count == 1 && !sanitized.DisplayOptions["Right"].SideBySide, "Normalize invalid preferences");
    foreach (string invalid in new[] { "{broken", "{\"SchemaVersion\":999}" })
    {
        File.WriteAllText(prefPath, invalid);
        var unusable = new AppPreferenceStore(prefPath);
        var fallback = unusable.Load(out loadError);
        Check(loadError is not null && fallback.PreferredPort is null, "Bad settings safely fall back");
        Check(!unusable.TrySave(configured, out _) && File.ReadAllText(prefPath) == invalid, "Do not overwrite unreadable/newer settings");
    }
    string orphan = prefPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
    string unrelated = Path.Combine(prefDir, "results.csv");
    File.WriteAllText(orphan, "orphan");
    File.WriteAllText(unrelated, "user export");
    Check(new AppPreferenceStore(prefPath).TryDelete(out _) && !File.Exists(prefPath) &&
        !File.Exists(orphan) && File.Exists(unrelated), "Cleanup preserves user exports");
    File.Delete(unrelated);
    Check(new AppPreferenceStore(prefPath).TryDelete(out _) && !Directory.Exists(prefDir),
        "Cleanup removes empty settings directory");
    Check(new AppPreferenceStore(prefPath).TryDelete(out _), "Cleanup is idempotent");
}
finally
{
    if (Directory.Exists(prefDir)) Directory.Delete(prefDir, recursive: true);
}
// CSV keeps authoritative millisecond precision and clearly marks simulation.
var exported = new CompletedAttempt(7, 2, 4073, 6808, DateTimeOffset.UnixEpoch);
var resultCsv = SessionExports.ResultsCsv([exported], false);
Check(resultCsv.EndsWith("7;2;1970-01-01T00:00:00.0000000+00:00;4,073;6,808;6,808;Časomíra;OneAttack;1;;;Dokončený\r\n", StringComparison.Ordinal), "Czech CSV result and timestamp");
Check(SessionExports.ResultsCsv([exported], true).Contains(";Simulace;OneAttack;1;;;Dokončený\r\n"), "CSV simulation source");
Check(SessionExports.ResultsCsv([], false).Split("\r\n").Length == 2, "Empty CSV contains headers only");
Check(resultCsv.StartsWith("Pokus;Dráha;") && resultCsv.Contains("Označení;Model časomíry;Stav pokusu\r\n") &&
    exported.DeviceProfileId is null && exported.DeviceModel is null, "Legacy result model remains unknown");
// The six demonstration scenarios advance on monotonic test time, not the serial transport.
var demoClock = new ManualClock();
var allModesDemo = new DemoSession(demoClock);
int completedDemos = 0;
foreach (var topology in TimingModes.All)
{
    Check(allModesDemo.SelectMode(topology.Mode) && allModesDemo.Configuration?.Mode == topology.Mode &&
        allModesDemo.Phase == AttemptPhase.Ready && allModesDemo.History.Count == completedDemos,
        "Mode selection keeps earlier simulation results");
    Check(allModesDemo.StartReplay() && allModesDemo.ReplayActive &&
        allModesDemo.Phase == AttemptPhase.Preparation &&
        !allModesDemo.SelectMode(LaneMode.OneAttack) && !allModesDemo.StartReplay(),
        "Simulation mode cannot change or restart during preparation");
    demoClock.Advance(4999);
    allModesDemo.AdvanceReplay();
    Check(allModesDemo.Phase == AttemptPhase.Preparation, "No premature simulated start");
    demoClock.Advance(1);
    allModesDemo.AdvanceReplay();
    Check(allModesDemo.Phase == AttemptPhase.Running && allModesDemo.History.Count == completedDemos, "Simulated start after five seconds");
    int firstTime = topology.Kind == MeasurementKind.IndependentLanes ? 6000 : topology.SelectLaneOnFirstResult ? 6808 : 5200;
    demoClock.Advance(firstTime - 1);
    allModesDemo.AdvanceReplay();
    Check(allModesDemo.History.Count == completedDemos && allModesDemo.LaneMeasurements.Count == 0 &&
        allModesDemo.LeftMilliseconds is null && allModesDemo.RightMilliseconds is null, "No captured values before first scheduled result");
    demoClock.Advance(1);
    allModesDemo.AdvanceReplay();
    if (topology.Mode != LaneMode.OneLane)
    {
        Check(allModesDemo.Phase == AttemptPhase.Running && allModesDemo.History.Count == completedDemos,
            "An unfinished simulation keeps timing");
        demoClock.Advance(20_000);
        allModesDemo.AdvanceReplay();
    }
    completedDemos++;
    var completedDemo = allModesDemo.History[^1];
    Check(!allModesDemo.ReplayActive && allModesDemo.Phase == AttemptPhase.Complete &&
        allModesDemo.History.Count == completedDemos && completedDemo.Mode == topology.Mode &&
        completedDemo.DeviceProfileId == TimingDeviceProfiles.Lv470Id && completedDemo.DeviceModel == "LV 4.70" &&
        (topology.SelectLaneOnFirstResult ? completedDemo.LeftMilliseconds == 12814 && completedDemo.RightMilliseconds == 6808 :
            completedDemo.LaneResults?.Length == topology.RequiredResults),
        "All six synthetic scenarios complete exactly once with the simulated device model");
    if (topology.Mode == LaneMode.FourLanes)
        Check(completedDemo.LaneResults!.OrderBy(lane => lane.ResultMilliseconds).Select(lane => lane.Lane).SequenceEqual([4, 2, 3, 1]),
            "Four-lane simulation finishes out of lane order");
    allModesDemo.AdvanceReplay();
    Check(allModesDemo.History.Count == completedDemos, "Delayed simulation ticks cannot duplicate history");
}
Check(allModesDemo.SelectMode(LaneMode.FourLanes) && allModesDemo.StartReplay(), "Start interrupted simulation");
demoClock.Advance(5000);
allModesDemo.AdvanceReplay();
demoClock.Advance(6000);
allModesDemo.AdvanceReplay();
Check(allModesDemo.LaneMeasurements.SequenceEqual([new LaneMeasurement(4, null, null, 6000)]),
    "Interrupted four-lane simulation has one official lane capture");
allModesDemo.ResetReplay();
demoClock.Advance(20_000);
allModesDemo.AdvanceReplay();
Check(!allModesDemo.ReplayActive && allModesDemo.Phase == AttemptPhase.Ready &&
    allModesDemo.LaneMeasurements.Count == 0 && allModesDemo.History.Count == completedDemos + 1 &&
    allModesDemo.History[^1].IsPartial &&
    allModesDemo.History[^1].LaneResults!.SequenceEqual([new LaneMeasurement(4, null, null, 6000)]),
    "Reset cancels pending simulation events and preserves only the captured lane as a partial attempt");
// Labels belong to one physical start, not to the following attempt.
var labeled = new DemoSession();
labeled.SetNextAttemptLabel("  SDH Nová Ves  ");
labeled.Apply([0xAB]);
Check(labeled.CurrentAttemptLabel == "SDH Nová Ves" && labeled.NextAttemptLabel == "", "Capture and consume draft at start");
labeled.SetNextAttemptLabel("wrong team");
labeled.Apply([0xBA, 1, 0, 0x68, 0x08]);
labeled.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(labeled.History[0].Label == "SDH Nová Ves", "Store label with completed attempt");
labeled.Apply([0xAA]);
labeled.Apply([0xA5]);
Check(labeled.CurrentAttemptLabel == "SDH Nová Ves", "Recall preserves label");
labeled.Apply([0xAA]);
labeled.SetNextAttemptLabel("aborted");
labeled.Apply([0xAB]);
labeled.Apply([0xAA]);
labeled.Apply([0xAB]);
labeled.Apply([0xBA, 1, 0, 0x68, 0x08]);
labeled.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(labeled.History.Count == 2 && labeled.History[1].Label is null, "Reset discards aborted label");
// Completed labels remain editable local metadata; physical captures and next draft stay unchanged.
var editDemo = new DemoSession();
editDemo.SetNextAttemptLabel("Původní");
editDemo.Apply([0xAB]);
editDemo.Apply([0xBA, 1, 0, 0x68, 0x08]);
editDemo.Apply([0xBA, 2, 1, 0x28, 0x14]);
var originalEdit = editDemo.History[0];
editDemo.SetNextAttemptLabel("Další tým");
Check(editDemo.TryChangeAttemptLabel(originalEdit, "  Opravený tým  ") &&
    editDemo.History[0] == (originalEdit with { Label = "Opravený tým" }) &&
    editDemo.CurrentAttemptLabel == "Opravený tým" && editDemo.NextAttemptLabel == "Další tým",
    "Relabel a completed attempt without changing captures, identity or next attempt draft");
Check(!editDemo.TryChangeAttemptLabel(originalEdit, "Stale") &&
    !editDemo.TryChangeAttemptLabel(editDemo.History[0], new string('a', 81)) &&
    !editDemo.TryChangeAttemptLabel(editDemo.History[0], "bad\nlabel"), "Reject stale and invalid label changes");
editDemo.Apply([0xAA]);
editDemo.Apply([0xA5]);
Check(editDemo.CurrentAttemptLabel == "Opravený tým", "Recall uses corrected cached label");
editDemo.Apply([0xAA]);
editDemo.Apply([0x55]);
Check(!editDemo.TryChangeAttemptLabel(editDemo.History[0], "Blocked"), "Cannot relabel during preparation");
editDemo.Apply([0xAB]);
Check(!editDemo.TryChangeAttemptLabel(editDemo.History[0], "Blocked"), "Cannot relabel during live attempt");
editDemo.Apply([0xAA]);
Check(editDemo.TryChangeAttemptLabel(editDemo.History[0], "  ") && editDemo.History[0].Label is null &&
    editDemo.History[0] == (originalEdit with { Label = null }), "Blank removes only the label");
var labeledRelay = new TimingSession(false);
var labeledParser = new Lv470ProtocolDecoder();
labeledRelay.BeginConnection();
labeledRelay.PortOpened();
labeledRelay.Receive(labeledParser.Feed(Convert.FromHexString("5A22A1AEADA3A6A9")));
labeledRelay.SetNextAttemptLabel("Štafeta A");
labeledRelay.Receive(labeledParser.Feed(Convert.FromHexString("ABBA06001951BA07004308")));
Check(labeledRelay.History.Count == 1 && labeledRelay.History[0].Label == "Štafeta A" && labeledRelay.History[0].DeviceProfileId == TimingDeviceProfiles.Lv470Id &&
    labeledRelay.History[0].DeviceModel == "LV 4.70", "Multi-lane history preserves one label per start");
Check(SessionExports.ResultsCsv(labeledRelay.History, false).Split("\r\n").Count(line => line.Contains("\"Štafeta A\";\"LV 4.70\"")) == 2, "CSV includes attempt label for each lane");
var labeledExport = exported with { Label = "=1;\"team\"" };
Check(SessionExports.ResultsCsv([labeledExport], false).Contains("\"'=1;\"\"team\"\"\""), "Quote and neutralize spreadsheet formulas in label");
var diagnosticText = SessionExports.DiagnosticsText([
    new(DateTimeOffset.UnixEpoch, "Konfigurace LV 4.70", "5A3A"),
    new(DateTimeOffset.UnixEpoch, "Chyba sériového portu: /private/test", "")
], false);
Check(diagnosticText.Contains("5A3A  Konfigurace LV 4.70") && diagnosticText.Contains("pouze příjem"), "Diagnostic export preserves HEX and source");
Check(diagnosticText.Contains("Chyba sériového portu") && !diagnosticText.Contains("/private/test"), "Diagnostic export omits OS error details");
Check(SessionExports.DiagnosticsText([], true).Contains("simulace"), "Diagnostic simulation source");
// Real LV 4.70 captures from 2026-12-29. Each case must work at every read boundary.
foreach (var (config, packets, expected) in new (string, string, LaneMeasurement[])[]
{
    ("5A21A1AEADA3A7A9", "BA06002744", [new(1, null, null, 2744)]),
    ("5A21A1AEADA3A7A9", "BA06017433", [new(1, null, null, 17433)]),
    ("5A22A1AEADA3A6A9", "BA06001951BA07004308", [new(1,null,null,1951),new(2,null,null,4308)]),
    ("5A22A1AEADA3A6A9", "BA07003042BA06005163", [new(1,null,null,5163),new(2,null,null,3042)]),
    ("5A23A1AEADA3A6A9", "BA06003781BA07005736BA08008222", [new(1,null,null,3781),new(2,null,null,5736),new(3,null,null,8222)]),
    ("5A23A1AEADA3A6A9", "BA08002798BA07005322BA06006113", [new(1,null,null,6113),new(2,null,null,5322),new(3,null,null,2798)]),
    ("5A24A1AEADA3A6A9", "BA06001901BA07004719BA08007709BA09011231", [new(1,null,null,1901),new(2,null,null,4719),new(3,null,null,7709),new(4,null,null,11231)]),
    ("5A24A1AEADA3A6A9", "BA09001562BA08003432BA07008472BA06009467", [new(1,null,null,9467),new(2,null,null,8472),new(3,null,null,3432),new(4,null,null,1562)]),
    ("5A2CA1AEADA3A6A9", "BA00001576BA02005001BA03008038BA05011265", [new(1,1576,5001,null),new(2,8038,11265,null)]),
    ("5A2CA1AEADA3A6A9", "BA04002727BA05007899BA01011530BA02013029", [new(1,13029,11530,null),new(2,7899,2727,null)]),
    ("5A2CA1AEADA3A6A9", "BA00001722BA04006750BA02009538BA05014597", [new(1,1722,9538,null),new(2,14597,6750,null)]),
    ("5A2CA1AEADA3A6A9", "BA01002615BA03006101BA05007773BA02009715", [new(1,9715,2615,null),new(2,6101,7773,null)])
})
{
    byte[] sequence = Convert.FromHexString(config + "AB" + packets);
    for (int split = 0; split <= sequence.Length; split++)
    {
        var parser = new Lv470ProtocolDecoder();
        var live = new TimingSession(false);
        live.BeginConnection();
        live.PortOpened();
        live.Receive(parser.Feed(sequence.AsSpan(0, split)));
        live.Receive(parser.Feed(sequence.AsSpan(split)));
        Check(live.Phase == AttemptPhase.Complete && live.History.Count == 1 &&
            live.LaneMeasurements.SequenceEqual(expected) &&
            live.History[0].LaneResults!.SequenceEqual(expected) &&
            live.UnknownCommunicationHex is null, "Observed multi-mode capture " + packets);
        live.Receive(parser.Feed(Convert.FromHexString(packets[^10..])));
        Check(live.History.Count == 1, "Duplicate last result cannot commit twice");
        live.Receive(parser.Feed([0xAA, 0xA5]));
        Check(live.Phase == AttemptPhase.Recall && live.LaneMeasurements.SequenceEqual(expected) &&
            live.History.Count == 1, "Synthetic recall of complete multi-mode capture");
        live.Receive(parser.Feed([0xAA]));
        Check(live.LaneMeasurements.Count == 0, "Reset clears multi-mode display");
    }
    if (expected.Length > 1)
    {
        var parser = new Lv470ProtocolDecoder();
        var live = new TimingSession(false);
        live.BeginConnection();
        live.PortOpened();
        live.Receive(parser.Feed(sequence.AsSpan(0, sequence.Length - 5)));
        Check(live.Phase == AttemptPhase.Running && live.History.Count == 0 &&
            live.GetTimingSnapshot().ElapsedMilliseconds.HasValue, "Missing final lane keeps measurement running");
        var captured = live.LaneMeasurements.Where(lane => lane.ResultMilliseconds.HasValue).ToArray();
        live.Receive(parser.Feed([0xAA, 0xA5]));
        Check(live.History.Count == 1 && live.History[0].IsPartial &&
            live.History[0].LaneResults!.SequenceEqual(captured) && captured.Length == expected.Length - 1 &&
            live.LaneMeasurements.Count == 0 && live.Phase == AttemptPhase.Recall,
            "Reset retains completed lanes; synthetic A5 has no cached times");
        live.Receive(parser.Feed([0xAA]));
        Check(live.History.Count == 1, "Repeated reset cannot duplicate partial history");
        live.Receive(parser.Feed([0xAB, 0xAA]));
        Check(live.History.Count == 1, "Reset without a completed lane adds no history");
    }
}
// Typed results and readiness use the active mode on the live path.
var relayReadiness = new TimingSession(false);
var relayDecoder = new Lv470ProtocolDecoder();
relayReadiness.BeginConnection();
relayReadiness.PortOpened();
relayReadiness.Receive(relayDecoder.Feed(Convert.FromHexString("5A21A1AEADA3A7A9AADF")));
Check(relayReadiness.Targets == new TargetStatus(true, false, false, false), "One-lane readiness ignores unused targets");
relayReadiness.Receive(relayDecoder.Feed([0xDE]));
Check(relayReadiness.Targets == new TargetStatus(false, false, false, false), "One-lane readiness uses L1 only");
// Conflicting duplicate, missing first side, and invalid identifiers never complete a run.
foreach (string bytes in new[] {
    "5A22A1AEADA3A6A9ABBA06001951BA06004308",
    "5A2CA1AEADA3A6A9ABBA02005001",
    "5A21A1AEADA3A7A9ABBA07004308"
})
{
    var parser = new Lv470ProtocolDecoder();
    var live = new TimingSession(false);
    live.BeginConnection();
    live.PortOpened();
    live.Receive(parser.Feed(Convert.FromHexString(bytes)));
    Check(live.Phase == AttemptPhase.DataError && live.History.Count == 0, "Invalid multi-mode result rejected");
}
var multiArchiveAttempt = new CompletedAttempt(8, 0, null, null, DateTimeOffset.UnixEpoch, LaneMode.TwoLanes,
    [new(1,null,null,5163), new(2,null,null,3042)]);
var multiCsv = SessionExports.ResultsCsv([multiArchiveAttempt], false);
Check(multiCsv.Contains(";;;5,163;Časomíra;TwoLanes;2") &&
    multiCsv.Contains(";;;3,042;Časomíra;TwoLanes;1"), "Relay CSV leaves attack side fields empty and ranks captured times");

// A transport failure during a second attempt retains only the authoritative earlier result.
var unplugged = new TimingSession(false);
var unplugParser = new Lv470ProtocolDecoder();
unplugged.BeginConnection();
unplugged.PortOpened();
unplugged.Receive(unplugParser.Feed(capture));
unplugged.Receive(unplugParser.Feed([0xAB, 0xBA, 0, 0, 0x40, 0x73]));
unplugged.Disconnect("synthetic transport loss");
Check(unplugged.History.Count == 1 && unplugged.Connection == DeviceConnection.Faulted &&
    unplugged.ActiveLane is null && unplugged.LeftMilliseconds is null && unplugged.GetTimingSnapshot() == default, "Unplug discards incomplete attempt only");
unplugged.BeginConnection();
unplugged.PortOpened();
unplugged.Receive(new Lv470ProtocolDecoder().Feed([0xAB]));
Check(unplugged.Connection == DeviceConnection.WaitingForConfiguration && unplugged.Phase == AttemptPhase.Unknown, "Reconnect requires configuration; no synthetic attempt");
// Clearing history is a local operation and never interrupts a physical attempt.
var clearable = new DemoSession();
clearable.Apply([0xAB]);
Check(!clearable.TryClearHistory() && clearable.Phase == AttemptPhase.Running, "Cannot clear history while measuring");
clearable.Apply([0xBA, 1, 0, 0x68, 0x08]);
clearable.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(clearable.History.Count == 1 && clearable.TryClearHistory() && clearable.History.Count == 0 &&
    clearable.Phase == AttemptPhase.Complete && clearable.LeftMilliseconds == 12814 && clearable.RightMilliseconds == 6808,
    "Clearing history retains the physical completed state");
clearable.Apply([0x55]);
Check(!clearable.TryClearHistory() && clearable.Phase == AttemptPhase.Preparation, "Cannot clear history during preparation");
clearable.Apply([0xAB]);
clearable.Apply([0xBA, 1, 0, 0x68, 0x08]);
clearable.Apply([0xBA, 2, 1, 0x28, 0x14]);
Check(clearable.History.Count == 1 && clearable.History[0].Number == 1, "After clear next attempt starts at one");
var historyDir = Path.Combine(Path.GetTempPath(), "firetime-history-" + Guid.NewGuid().ToString("N"));
var historyPath = Path.Combine(historyDir, "results.json");
try
{
    var store = new AttemptHistoryStore(historyPath);
    var initialArchive = store.Load(out var archiveError);
    Check(initialArchive.Active.Attempts.Length == 0 && archiveError is null, "Missing archive starts empty");
    Check(store.TrySave(initialArchive.WithAttempts([exported]), out _), "Save completed attempt");
    var loaded = new AttemptHistoryStore(historyPath).Load(out archiveError);
    Check(archiveError is null && loaded.Active.Attempts.SequenceEqual([exported]), "Durable results round trip");
    var restored = new TimingSession(false, restoredHistory: loaded.Active.Attempts);
    Check(restored.History.Count == 1 && restored.AttemptNumber == 7 && restored.Phase == AttemptPhase.Unknown, "Restore history without live state");
    restored.BeginConnection();
    restored.PortOpened();
    restored.Receive(new Lv470ProtocolDecoder().Feed(capture));
    Check(restored.History.Count == 2 && restored.History[1].Number == 8 && restored.History[0].DeviceModel is null &&
        restored.History[1].DeviceProfileId == TimingDeviceProfiles.Lv470Id && restored.History[1].DeviceModel == "LV 4.70", "Restored history numbering");
    Check(store.TrySave(loaded.WithAttempts(restored.History), out _) && Directory.GetFiles(historyDir).Length == 2 && File.Exists(store.BackupFilePath) &&
        Directory.GetFiles(store.BackupDirectoryPath).Length == 1, "Atomic archive replacement with recovery copies");
    var beforeEdit = restored.History[1];
    Check(!restored.TryChangeAttemptLabel(beforeEdit, "New name") &&
        !restored.TryChangeAttemptLabel(beforeEdit, "New name", _ => false) &&
        ReferenceEquals(restored.History[1], beforeEdit) &&
        restored.CurrentAttemptLabel == beforeEdit.Label,
        "Live edit requires durable commit; failed write leaves capture and cache unchanged");
    Check(restored.TryChangeAttemptLabel(beforeEdit, "SDH Test", proposed =>
        store.TrySave(loaded.WithAttempts(proposed), out _)), "Commit label edit to live archive");
    var afterEdit = new AttemptHistoryStore(historyPath).Load(out archiveError);
    Check(archiveError is null && afterEdit.Active.Attempts[1] == (beforeEdit with { Label = "SDH Test" }) &&
        restored.History[1] == afterEdit.Active.Attempts[1] &&
        SessionExports.ResultsCsv(restored.History, false).Contains("\"SDH Test\";\"LV 4.70\""),
        "Corrected live label persists and exports without altering result or model");
    Check(store.TrySave(loaded.WithAttempts([]), out _) &&
        new AttemptHistoryStore(historyPath).Load(out _).Active.Attempts.Length == 0,
        "Explicit history clear survives restart");

    Check(store.TrySave(initialArchive.WithAttempts([exported with { Label = "SDH Nová Ves" }, multiArchiveAttempt with { DeviceProfileId = TimingDeviceProfiles.Lv470Id, DeviceModel = "LV 4.70" }]), out _), "Save mixed-mode history");
    var mixedArchive = new AttemptHistoryStore(historyPath).Load(out archiveError);
    Check(archiveError is null && mixedArchive.Active.Attempts.Length == 2 && mixedArchive.Active.Attempts[0].Label == "SDH Nová Ves" &&
        mixedArchive.Active.Attempts[1].LaneResults!.SequenceEqual(multiArchiveAttempt.LaneResults!) &&
        mixedArchive.Active.Attempts[1].DeviceProfileId == TimingDeviceProfiles.Lv470Id && mixedArchive.Active.Attempts[1].DeviceModel == "LV 4.70",
        "Mixed-mode archive round trip");
    var partial = multiArchiveAttempt with { LaneResults = [multiArchiveAttempt.LaneResults![0]], IsPartial = true };
    var partialCsv = SessionExports.ResultsCsv([partial], false);
    Check(partialCsv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length == 2 &&
        partialCsv.EndsWith(";Neúplný\r\n", StringComparison.Ordinal), "Partial CSV marks captured lane without inventing missing results");
    Check(store.TrySave(initialArchive.WithAttempts([partial]), out _) &&
        store.Load(out archiveError).Active.Attempts.Single().IsPartial && archiveError is null,
        "Partial attempt survives restart");
    Check(!store.TrySave(initialArchive.WithAttempts([partial with { IsPartial = false }]), out _),
        "Incomplete result must be explicitly marked partial");
    var deletionArchive = store.Load(out _);
    var deletionSession = new TimingSession(false, restoredHistory: deletionArchive.Active.Attempts);
    var selected = deletionSession.History.Single();
    Check(!deletionSession.TryDeleteAttempt(selected, _ => false) && deletionSession.History.Count == 1,
        "Failed deletion preserves history");
    Check(deletionSession.TryDeleteAttempt(selected, proposed =>
        store.TrySave(deletionArchive.WithDeletedAttempt(proposed, selected.Number), out _)),
        "Delete selected grouped attempt durably");
    var afterRemoval = store.Load(out _);
    Check(afterRemoval.Active.Attempts.Length == 0 && afterRemoval.Active.LastDeletedAttemptNumber == selected.Number &&
        new TimingSession(false, restoredHistory: afterRemoval.Active.Attempts,
            restoredSequence: afterRemoval.Active.LastDeletedAttemptNumber).AttemptNumber == selected.Number,
        "Deleted attempt number remains reserved after restart");
    // A prior alpha's archive is imported before any replacement.
    File.WriteAllText(historyPath, System.Text.Json.JsonSerializer.Serialize(new { SchemaVersion = 1, Attempts = new[] { exported } }));
    var migrated = store.Load(out archiveError);
    Check(archiveError is null && migrated.Active.Attempts.SequenceEqual([exported]) && migrated.Archived.Length == 0,
        "Migrate version one without dropping results");
    var now = DateTimeOffset.UtcNow;
    var training = migrated.StartNew("Trénink", ResultSessionKind.Training, now, restored.History);
    Check(training.Active.Attempts.Length == 0 && training.Active.Kind == ResultSessionKind.Training &&
        training.Archived.Length == 1 && training.Archived[0].Attempts.SequenceEqual(restored.History) &&
        training.Archived[0].EndedAt == now, "Archive current results, including unsaved attempts, on new training");
    Check(store.TrySave(training, out _), "Atomically switch active session");
    var reopened = new AttemptHistoryStore(historyPath).Load(out archiveError);
    Check(archiveError is null && reopened.Active.Id == training.Active.Id &&
        reopened.Active.Name == "Trénink" && reopened.Archived[0].Attempts.SequenceEqual(restored.History),
        "Named sessions and past results survive restart");
    var competition = reopened.StartNew("Soutěž", ResultSessionKind.Competition, now, [exported]);
    Check(competition.Active.Id != reopened.Active.Id && competition.Archived.Length == 2,
        "Successive sessions retain all nonempty histories");
    Check(store.TrySave(competition.WithAttempts([]), out _) &&
        new AttemptHistoryStore(historyPath).Load(out _).Archived.Length == 2,
        "Clearing current session preserves earlier archives");
    Check(competition.StartNew("Další", ResultSessionKind.Training, now, []).Archived.Length == 2,
        "Empty sessions do not create archive entries");
    var oldArchivedAttempt = competition.Archived[1].Attempts[0];
    Guid archivedId = competition.Archived[1].Id;
    Check(!competition.TryChangeArchivedAttemptLabel(competition.Active.Id, oldArchivedAttempt, "Wrong", out _) &&
        !competition.TryChangeArchivedAttemptLabel(competition.Archived[0].Id, oldArchivedAttempt with { }, "Wrong", out _),
        "Archive label edit requires an existing archived session and exact current record");
    Check(competition.TryChangeArchivedAttemptLabel(archivedId, oldArchivedAttempt, "Archivovaný tým", out var relabeledArchive) &&
        relabeledArchive.Archived[1].Attempts[0] == (oldArchivedAttempt with { Label = "Archivovaný tým" }) &&
        ReferenceEquals(relabeledArchive.Archived[0], competition.Archived[0]) &&
        ReferenceEquals(relabeledArchive.Active, competition.Active) &&
        ReferenceEquals(competition.Archived[1].Attempts[0], oldArchivedAttempt), "Edit only selected archived attempt");
    Check(store.TrySave(relabeledArchive, out _) &&
        new AttemptHistoryStore(historyPath).Load(out _).Archived[1].Attempts[0].Label == "Archivovaný tým",
        "Archived label edit survives reopening");
    Check(relabeledArchive.TryDeleteArchivedAttempt(archivedId, relabeledArchive.Archived[1].Attempts[0], out var deletedAttempt) &&
        deletedAttempt.Archived[1].Attempts.Length == 0 &&
        ReferenceEquals(deletedAttempt.Archived[0], relabeledArchive.Archived[0]) &&
        ReferenceEquals(deletedAttempt.Active, relabeledArchive.Active),
        "Delete only selected archived attempt");
    var duplicateNames = competition with
    {
        Archived = [competition.Archived[0], competition.Archived[1] with { Name = competition.Archived[0].Name }]
    };
    var activeResults = duplicateNames.WithAttempts([exported]);
    Check(!activeResults.TryRemoveArchived(activeResults.Active.Id, out var unchanged) &&
        ReferenceEquals(unchanged, activeResults), "Cannot delete active session through archive removal");
    Check(!activeResults.TryRemoveArchived(Guid.NewGuid(), out _), "Cannot delete unknown archived session");
    Check(activeResults.TryRemoveArchived(activeResults.Archived[0].Id, out var removed) &&
        removed.Archived.Length == 1 && removed.Archived[0].Id == activeResults.Archived[1].Id &&
        removed.Active.Attempts.SequenceEqual([exported]) && activeResults.Archived.Length == 2,
        "Delete only the selected archive by ID, even with duplicate names, and preserve active results");
    Check(store.TrySave(removed, out _), "Persist archive deletion");
    var afterDelete = new AttemptHistoryStore(historyPath).Load(out archiveError);
    Check(archiveError is null && afterDelete.Archived.Length == 1 &&
        afterDelete.Archived[0].Id == activeResults.Archived[1].Id &&
        afterDelete.Active.Id == activeResults.Active.Id && afterDelete.Active.Attempts.SequenceEqual([exported]),
        "Archive deletion survives restart without changing active results or other archives");
    Check(!HistoryArchive.ValidName(" ") && !HistoryArchive.ValidName("a\nb"), "Reject invalid names");
    string before = File.ReadAllText(historyPath);
    Check(!store.TrySave(competition with { Archived = [competition.Active] }, out _) &&
        File.ReadAllText(historyPath) == before, "Reject invalid archive without altering durable results");
    foreach (string invalid in new[] { "{broken", "{\"SchemaVersion\":999}" })
    {
        File.WriteAllText(historyPath, invalid);
        var brokenArchive = new AttemptHistoryStore(historyPath);
        Check(brokenArchive.Load(out archiveError).Active.Attempts.Length == 0 && archiveError is not null &&
            !brokenArchive.TrySave(competition, out _) && File.ReadAllText(historyPath) == invalid,
            "Do not overwrite corrupt or unknown archive");
    }
    Check(new AppPreferenceStore(Path.Combine(historyDir, "settings.json")).TryDelete(out _) && File.Exists(historyPath), "Uninstall preserves live results");
}
finally { if (Directory.Exists(historyDir)) Directory.Delete(historyDir, true); }
// A deliberately different test-only wire protocol proves live session independence.
var synthetic = new TimingDeviceProfile("test-only", "Synthetic", new(19200, 7, DeviceParity.Even,
    DeviceStopBits.Two, 500), () => new SyntheticDecoder(), 0, 100_000,
    new(new[] { LaneMode.OneAttack }, true, false, false, DeviceSetting.None, MaximumResultMilliseconds: 100_000));
var syntheticClock = new ManualClock();
var syntheticSession = new TimingSession(false, syntheticClock);
syntheticSession.BeginConnection(synthetic);
syntheticSession.PortOpened();
var syntheticDecoder = synthetic.CreateDecoder();
syntheticSession.Receive(syntheticDecoder.Feed([0x11, 0x22]));
Check(syntheticSession.Configuration?.PreparationSeconds == 180 &&
    syntheticSession.Phase == AttemptPhase.Preparation &&
    syntheticSession.GetTimingSnapshot().PreparationRemainingSeconds == 180, "Selected profile configuration and countdown policy");
syntheticSession.Receive(syntheticDecoder.Feed([0x33, 0x44, 0x66]));
Check(syntheticSession.History.Count == 1 && syntheticSession.History[0].ResultMilliseconds == 12000 &&
    syntheticSession.History[0].DeviceProfileId == "test-only" && syntheticSession.History[0].DeviceModel == "Synthetic" &&
    syntheticSession.Events.Any(e => e.Description == "Konfigurace Synthetic" && e.Hex == "11"),
    "Different wire bytes produce typed domain events with raw diagnostics");
// A profile with no preparation, target mask or display settings cannot claim them.
var minimal = synthetic with { Capabilities = new(new[] { LaneMode.OneAttack }, false, false, false, DeviceSetting.None) };
var minimalSession = new TimingSession(false);
minimalSession.BeginConnection(minimal);
minimalSession.PortOpened();
minimalSession.Receive([new(TimingMessageKind.Configuration, [0x11], Settings: new(new(0, LaneMode.OneAttack), true, true, null, 2, true, InfoDisplayMode.SideAndOverall, true))]);
Check(minimalSession.Configuration.HasValue && minimalSession.SwitchingTargets is null &&
    minimalSession.TargetTime is null && minimalSession.InfoDisplay is null && minimalSession.ExternalDisplayLabel(AttackSide.Left) is null,
    "Unsupported device settings cannot leak into session");
minimalSession.Receive([new(TimingMessageKind.Reset, []), new(TimingMessageKind.Targets, [], Targets: new(true, true, true, true)),
    new(TimingMessageKind.Preparation, []), new(TimingMessageKind.Recall, [])]);
Check(minimalSession.Phase == AttemptPhase.Ready && minimalSession.Targets is null, "Unsupported features do not change phase or readiness");
minimalSession.Receive([new(TimingMessageKind.Start, []),
    new(TimingMessageKind.SideResult, [0x51], Side: new(1, AttackSide.Right, 12100)),
    new(TimingMessageKind.SideResult, [0x52], Side: new(1, AttackSide.Left, 9500))]);
Check(minimalSession.History.Count == 1 && minimalSession.History[0] is { LeftMilliseconds: 9500, RightMilliseconds: 12100 } &&
    minimalSession.IsResultSide(AttackSide.Right), "Absolute side times may arrive in reverse order without LV first/final semantics");
minimalSession.Receive([new(TimingMessageKind.Configuration, [], Settings: new(new(0, LaneMode.TwoAttacks)))]);
Check(minimalSession.Connection == DeviceConnection.WaitingForConfiguration && minimalSession.Configuration is null, "Reject modes absent from selected capabilities");
var independent = synthetic with { Capabilities = new(new[] { LaneMode.ThreeLanes }, false, false, false, DeviceSetting.None, MaximumResultMilliseconds: 150_000) };
var independentSession = new TimingSession(false);
independentSession.BeginConnection(independent);
independentSession.PortOpened();
independentSession.Receive([new(TimingMessageKind.Configuration, [], Settings: new(new(0, LaneMode.ThreeLanes))), new(TimingMessageKind.Start, []),
    new(TimingMessageKind.RelayResult, [], Relay: new(4, 8000))]);
Check(independentSession.Phase == AttemptPhase.DataError && independentSession.History.Count == 0, "Invalid lane ID cannot create a result even from a typed decoder");
independentSession.Receive([new(TimingMessageKind.Reset, []), new(TimingMessageKind.Start, []),
    new(TimingMessageKind.RelayResult, [], Relay: new(3, 120_000)),
    new(TimingMessageKind.RelayResult, [], Relay: new(1, 110_000)),
    new(TimingMessageKind.RelayResult, [], Relay: new(2, 130_000))]);
Check(independentSession.History.Count == 1 && independentSession.History[0].LaneResults!.Length == 3,
    "Generic lane topology finishes all declared lanes, independently of local elapsed display ceiling");
Check(TimingDeviceProfiles.All.Count == 1 && TimingDeviceProfiles.Find("test-only") is null &&
    TimingDeviceProfiles.Find("lv-4.57") is null, "Unknown or synthetic models are never offered");
Check(!ReferenceEquals(TimingDeviceProfiles.Lv470.CreateDecoder(), TimingDeviceProfiles.Lv470.CreateDecoder()),
    "Every connection owns a fresh decoder");
Check(new AppPreferences().Normalize().TimerProfileId == TimingDeviceProfiles.Lv470Id &&
    new AppPreferences { TimerProfileId = "lv-4.57" }.Normalize().TimerProfile is null,
    "Migrate known legacy preferences but never substitute an unknown explicit profile");

// Localization never alters captured values, protocol bytes or the export contract.
var englishUi = new UiText("en");
var czechUi = new UiText();
Check(new UiText("unknown").Language == UiText.DefaultLanguage &&
    new AppPreferences { Language = "unknown" }.Normalize().Language == UiText.DefaultLanguage,
    "Unsupported languages fall back to Czech");
Check(englishUi.Translate("Přehled") == "Dashboard" && czechUi.Translate("Přehled") == "Přehled" &&
    englishUi.Translate("unlisted") == "unlisted", "Catalog and fallback");
foreach (var translation in UiText.EnglishTranslations)
{
    var sourceArgs = System.Text.RegularExpressions.Regex.Matches(translation.Key, @"\{\d+[^}]*\}").Select(m => m.Value).Order().ToArray();
    var translatedArgs = System.Text.RegularExpressions.Regex.Matches(translation.Value, @"\{\d+[^}]*\}").Select(m => m.Value).Order().ToArray();
    Check(sourceArgs.SequenceEqual(translatedArgs), $"Translation preserves format arguments: {translation.Key}");
    Check(System.Text.CompositeFormat.Parse(translation.Key).MinimumArgumentCount ==
        System.Text.CompositeFormat.Parse(translation.Value).MinimumArgumentCount, "Valid composite formats");
}
Check(englishUi.Format($"Výsledný čas – dráha {2}") == "Final time – lane 2", "Translated dynamic diagnostic");
Check(englishUi.Format($"{12.345m:0.000}") == "12.345" && czechUi.Format($"{12.345m:0.000}") == "12,345", "Localized numeric presentation");
var localizedEvents = new[] { new SessionEvent(DateTimeOffset.UnixEpoch, "Start měření", "AB", new("Start měření")),
    new SessionEvent(DateTimeOffset.UnixEpoch, "Chyba sériového portu: /private/test", "", DiagnosticMessage.F($"Chyba sériového portu: {"/private/test"}")) };
var englishLog = SessionExports.DiagnosticsText(localizedEvents, false, englishUi);
Check(englishLog.Contains("AB  Measurement start") && !englishLog.Contains("/private/test") &&
    localizedEvents[0].Description == "Start měření", "Localized diagnostics keep raw data and omit private details");
Check(SessionExports.ResultsCsv([exported], false) == resultCsv, "Localization preserves CSV");
BetaRegressionChecks.Run();
await UpdateChecks.RunAsync();
Console.WriteLine("All FireTime session, serial framing, preference and update checks passed.");

sealed class ManualClock : TimeProvider
{
    private long timestamp;
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => timestamp;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(timestamp);
    public void Advance(long milliseconds) => timestamp += milliseconds;
}

sealed class SyntheticDecoder : ITimingProtocolDecoder
{
    public IReadOnlyList<TimingMessage> Feed(ReadOnlySpan<byte> bytes)
    {
        var messages = new List<TimingMessage>();
        foreach (byte value in bytes)
            messages.Add(value switch
            {
                0x11 => new(TimingMessageKind.Configuration, [value], Settings: new(new(180, LaneMode.OneAttack))),
                0x22 => new(TimingMessageKind.Preparation, [value]),
                0x33 => new(TimingMessageKind.Start, [value]),
                0x44 => new(TimingMessageKind.SideResult, [value], Side: new(1, AttackSide.Left, 10000)),
                0x66 => new(TimingMessageKind.SideResult, [value], Side: new(1, AttackSide.Right, 12000)),
                _ => new(TimingMessageKind.Unknown, [value])
            });
        return messages;
    }

    public IReadOnlyList<TimingMessage> FlushGap() => [];
}
