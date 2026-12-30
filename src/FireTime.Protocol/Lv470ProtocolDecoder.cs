// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.


namespace FireTime.Protocol;

/// <summary>Maps LV 4.70 wire frames into protocol-independent domain messages.</summary>
public sealed class Lv470ProtocolDecoder : ITimingProtocolDecoder
{
    private readonly Lv470StreamDecoder stream = new();
    private LaneMode? mode;

    public IReadOnlyList<TimingMessage> Feed(ReadOnlySpan<byte> bytes) => Translate(stream.Feed(bytes));
    public IReadOnlyList<TimingMessage> FlushGap() => Translate(stream.FlushGap());

    private IReadOnlyList<TimingMessage> Translate(IReadOnlyList<Lv470Frame> frames)
    {
        var messages = new List<TimingMessage>(frames.Count);
        foreach (var frame in frames)
        {
            byte[] b = frame.Bytes;
            if (frame.Kind == Lv470FrameKind.Configuration &&
                Lv470Decoder.TryDecodeConfiguration(b.AsSpan(0, 2), out var config))
            {
                mode = config.Mode;
                bool? targetTime = Lv470Decoder.DecodeTargetTime(b[2], b[3]);
                messages.Add(new(TimingMessageKind.Configuration, b, Settings: new(config,
                    Lv470Decoder.DecodeSwitchingTargets(b[2]), targetTime, targetTime is null ? b[3] : null,
                    Lv470Decoder.DecodeTargetLedCount(b[4]), Lv470Decoder.DecodeFinalTimeFlashes(b[5]),
                    Lv470Decoder.DecodeInfoDisplay(b[6]), Lv470Decoder.DecodeBottomRowTime(b[7]))));
            }
            else if (frame.Kind == Lv470FrameKind.Invalid)
            {
                mode = null;
                messages.Add(new(TimingMessageKind.InvalidConfiguration, b));
            }
            else if (frame.Kind == Lv470FrameKind.InvalidResult)
                messages.Add(new(TimingMessageKind.InvalidResult, b));
            else if (frame.Kind == Lv470FrameKind.Event)
            {
                if (Lv470Decoder.TryDecodeAttackResult(b, mode, out var result))
                    messages.Add(new(TimingMessageKind.AttackResult, b, Result: result));
                else if (Lv470Decoder.TryDecodeRelayResult(b, mode, out var relay))
                    messages.Add(new(TimingMessageKind.RelayResult, b, Relay: relay));
                else if (b.Length == 1 &&
                    Lv470Decoder.TryDecodeTargetStatus(b[0], out var targets))
                    messages.Add(new(TimingMessageKind.Targets, b, Targets: targets));
                else
                    messages.Add(new(b.Length == 1 ? b[0] switch
                    {
                        0xAA => TimingMessageKind.Reset,
                        0xAB => TimingMessageKind.Start,
                        0x55 => TimingMessageKind.Preparation,
                        0xA5 => TimingMessageKind.Recall,
                        _ => TimingMessageKind.Unknown
                    } : TimingMessageKind.Unknown, b));
            }
            else
                messages.Add(new((Lv470Decoder.IsResult(b, LaneMode.OneAttack) || Lv470Decoder.IsResult(b, LaneMode.FourLanes))
                    ? TimingMessageKind.RecognizableTime : TimingMessageKind.Unknown, b));
        }
        return messages;
    }
}

