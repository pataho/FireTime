// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Protocol;

namespace FireTime.Core;

/// <summary>Local demonstration. It uses typed events; only its legacy regression fixture decodes LV bytes.</summary>
public sealed class DemoSession : TimingSession
{
    private readonly TimeProvider demoClock;
    private readonly record struct DemoStep(int Milliseconds, TimingMessage Message);
    private IReadOnlyList<DemoStep> steps = [];
    private int nextStep;
    private long preparationStarted;
    private bool measurementStarted;
    public bool ReplayActive { get; private set; }

    public DemoSession(TimeProvider? clock = null) : base(true, clock)
    {
        demoClock = clock ?? TimeProvider.System;
        SelectMode(LaneMode.OneAttack);
    }

    /// <summary>Change only the local simulation configuration; keep earlier simulated results.</summary>
    public bool SelectMode(LaneMode mode)
    {
        if (ReplayActive || Phase == AttemptPhase.Running || !Capabilities.Supports(mode) || TimingModes.Find(mode) is null)
            return false;
        Emit(new(TimingMessageKind.Configuration, [], Settings: new(new(180, mode),
            false, true, null, 2, true, InfoDisplayMode.SideAndOverall, true)));
        Emit(new(TimingMessageKind.Reset, []));
        Emit(new(TimingMessageKind.Targets, [], Targets: new(false, false, false, false)));
        return true;
    }

    /// <summary>All times in these scenarios are synthetic examples, not official results.</summary>
    private static IReadOnlyList<DemoStep> Scenario(TimingModeDefinition mode)
    {
        static DemoStep Attack(int lane, AttackSide? first, int ms) =>
            new(ms, new(TimingMessageKind.AttackResult, [], Result: new(lane, first, ms)));
        static DemoStep Relay(int lane, int ms) =>
            new(ms, new(TimingMessageKind.RelayResult, [], Relay: new(lane, ms)));
        if (mode.Kind == MeasurementKind.IndependentLanes)
            return new[] { 4, 2, 3, 1 }.Where(mode.ContainsLane)
                .Select((lane, index) => Relay(lane, 6000 + index * 2000)).ToArray();
        if (mode.SelectLaneOnFirstResult)
            return [Attack(1, AttackSide.Right, 6808), Attack(1, null, 12814)];
        return [Attack(1, AttackSide.Right, 5200), Attack(2, AttackSide.Left, 6500),
            Attack(2, null, 10400), Attack(1, null, 12814)];
    }

    public bool StartReplay()
    {
        if (ReplayActive || MeasurementMode is not { } mode || Phase == AttemptPhase.Running) return false;
        steps = Scenario(mode);
        nextStep = 0;
        measurementStarted = false;
        ReplayActive = true;
        preparationStarted = demoClock.GetTimestamp();
        Emit(new(TimingMessageKind.Reset, []));
        Emit(new(TimingMessageKind.Preparation, []));
        return true;
    }

    /// <summary>Advance on the UI timer. Deliver all due captures in order even if a tick is delayed.</summary>
    public void AdvanceReplay()
    {
        if (!ReplayActive) return;
        if (!measurementStarted)
        {
            if (demoClock.GetElapsedTime(preparationStarted) < TimeSpan.FromSeconds(5)) return;
            measurementStarted = true;
            Emit(new(TimingMessageKind.Start, []));
        }
        if (GetTimingSnapshot().ElapsedMilliseconds is not int elapsed) return;
        while (ReplayActive && nextStep < steps.Count && steps[nextStep].Milliseconds <= elapsed)
        {
            var step = steps[nextStep++];
            if (nextStep == steps.Count) ReplayActive = false;
            Emit(step.Message);
        }
    }

    public void ResetReplay()
    {
        ReplayActive = false;
        measurementStarted = false;
        nextStep = 0;
        steps = [];
        Emit(new(TimingMessageKind.Reset, []));
    }

    public void Emit(TimingMessage message) => ApplySimulation(message);

    /// <summary>Replay already-delimited LV fixtures for existing regression tests, never a live injection.</summary>
    public void Apply(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return;
        byte[] raw = bytes.ToArray();
        if (Lv470Decoder.TryDecodeConfiguration(bytes, out var configuration))
            Emit(new(TimingMessageKind.Configuration, raw, Settings: new(configuration, SwitchingTargets, TargetTime,
                TargetTimeAnomaly, TargetLedCount, FinalTimeFlashes, InfoDisplay, BottomRowTime)));
        else if (Lv470Decoder.TryDecodeAttackResult(bytes, Configuration?.Mode, out var attack))
            Emit(new(TimingMessageKind.AttackResult, raw, Result: attack));
        else if (Lv470Decoder.TryDecodeRelayResult(bytes, Configuration?.Mode, out var relay))
            Emit(new(TimingMessageKind.RelayResult, raw, Relay: relay));
        else if (bytes.Length == 1 && Lv470Decoder.TryDecodeTargetStatus(bytes[0], out var targets))
            Emit(new(TimingMessageKind.Targets, raw, Targets: targets));
        else
            Emit(new(bytes.Length == 1 ? bytes[0] switch
            {
                0x55 => TimingMessageKind.Preparation,
                0xAB => TimingMessageKind.Start,
                0xAA => TimingMessageKind.Reset,
                0xA5 => TimingMessageKind.Recall,
                _ => TimingMessageKind.Unknown
            } : TimingMessageKind.Unknown, raw));
    }
}
