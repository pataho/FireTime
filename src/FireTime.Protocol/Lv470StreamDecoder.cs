// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Protocol;

public enum Lv470FrameKind { Configuration, Event, Unknown, Invalid, InvalidResult }
public sealed record Lv470Frame(Lv470FrameKind Kind, byte[] Bytes);

/// <summary>Conservative decoder for observed LV 4.70 bursts. Call FlushGap after a quiet interval.</summary>
public sealed class Lv470StreamDecoder
{
    private readonly List<byte> pending = [];
    private int expected;
    private bool opaque;
    private LaneMode? mode;

    public static bool IsConfiguration(ReadOnlySpan<byte> bytes) =>
        bytes.Length == 8 &&
        Lv470Decoder.TryDecodeConfiguration(bytes[..2], out _) &&
        bytes[2] is 0xA1 or 0xA2 &&
        (bytes[3] is 0xAC or 0xAE or 0xF2 or 0xF4 or 0xFF ||
            Lv470Decoder.DecodeTargetTime(bytes[2], bytes[3]).HasValue) &&
        Lv470Decoder.DecodeTargetLedCount(bytes[4]).HasValue &&
        Lv470Decoder.DecodeFinalTimeFlashes(bytes[5]).HasValue &&
        Lv470Decoder.DecodeInfoDisplay(bytes[6]).HasValue &&
        Lv470Decoder.DecodeBottomRowTime(bytes[7]).HasValue;

    public IReadOnlyList<Lv470Frame> Feed(ReadOnlySpan<byte> bytes)
    {
        var frames = new List<Lv470Frame>();
        foreach (byte value in bytes)
        {
            if (opaque)
            {
                pending.Add(value);
                if (pending.Count == 256) Emit(frames, Lv470FrameKind.Unknown);
                continue;
            }

            if (expected != 0)
            {
                pending.Add(value);
                if (pending.Count != expected) continue;
                byte[] frame = pending.ToArray();
                if (frame[0] == 0x5A)
                {
                    if (IsConfiguration(frame) && Lv470Decoder.TryDecodeConfiguration(frame.AsSpan(0, 2), out var config))
                    {
                        mode = config.Mode;
                        Emit(frames, Lv470FrameKind.Configuration);
                    }
                    else
                    {
                        mode = null;
                        Emit(frames, Lv470FrameKind.Invalid);
                        opaque = true; // do not interpret remaining payload as events
                    }
                }
                else if (Lv470Decoder.IsResult(frame, mode))
                    Emit(frames, Lv470FrameKind.Event);
                else
                {
                    Emit(frames, Lv470FrameKind.InvalidResult);
                    opaque = true;
                }
                expected = 0;
                continue;
            }

            if (value == 0x5A)
            {
                expected = 8;
                pending.Add(value);
            }
            else if (value == 0xBA)
            {
                pending.Add(value);
                if (mode.HasValue) expected = 5;
                else opaque = true; // no synchronized mode; quarantine until silence
            }
            else
            {
                bool known = value is 0x55 or 0xA5 or 0xAA or 0xAB or >= 0xD0 and <= 0xDF;
                frames.Add(new(known ? Lv470FrameKind.Event : Lv470FrameKind.Unknown, [value]));
            }
        }
        return frames;
    }

    public IReadOnlyList<Lv470Frame> FlushGap()
    {
        var frames = new List<Lv470Frame>();
        if (pending.Count > 0) Emit(frames, opaque ? Lv470FrameKind.Unknown : expected == 5 ? Lv470FrameKind.InvalidResult : Lv470FrameKind.Invalid);
        if (expected == 8) mode = null;
        expected = 0;
        opaque = false;
        return frames;
    }

    private void Emit(List<Lv470Frame> frames, Lv470FrameKind kind)
    {
        frames.Add(new(kind, pending.ToArray()));
        pending.Clear();
    }
}

