// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Protocol;

namespace FireTime.Core;

/// <summary>Local demonstration. It uses typed events; only its legacy regression fixture decodes LV bytes.</summary>
public sealed class DemoSession : TimingSession
{
    public DemoSession(TimeProvider? clock = null) : base(true, clock)
    {
        Emit(new(TimingMessageKind.Configuration, [], Settings: new(new(180, LaneMode.OneAttack),
            false, true, null, 2, true, InfoDisplayMode.SideAndOverall, true)));
        Emit(new(TimingMessageKind.Reset, []));
        Emit(new(TimingMessageKind.Targets, [], Targets: new(false, false, false, false)));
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
