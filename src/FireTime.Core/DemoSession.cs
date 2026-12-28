using FireTime.Protocol;

namespace FireTime.Core;

public enum AttemptPhase { Ready, Preparation, Running, Complete }
public sealed record SessionEvent(DateTimeOffset Timestamp, string Description, string Hex);
public sealed record CompletedAttempt(int Number, int LeftMilliseconds, int RightMilliseconds, DateTimeOffset FinishedAt)
{
    public int ResultMilliseconds => Math.Max(LeftMilliseconds, RightMilliseconds);
}

/// <summary>PC-derived timing estimates, separate from the captured result fields.</summary>
public readonly record struct TimingSnapshot(int? PreparationRemainingSeconds, int? ElapsedMilliseconds, bool StartHighlight);

/// <summary>In-memory replay of observed LV 4.70 messages. Never opens a device or produces official results.</summary>
public sealed class DemoSession
{
    private readonly TimeProvider clock;
    private long? phaseStarted;
    private int? preparationDurationSeconds;
    private readonly List<SessionEvent> events = [];
    private readonly List<CompletedAttempt> history = [];
    public IReadOnlyList<SessionEvent> Events => events;
    public IReadOnlyList<CompletedAttempt> History => history;
    public TimerConfiguration? Configuration { get; private set; }
    public TargetStatus? Targets { get; private set; }
    public bool? SwitchingTargets { get; private set; }
    public bool? TargetTime { get; private set; }
    public AttemptPhase Phase { get; private set; }
    public int? LeftMilliseconds { get; private set; }
    public int? RightMilliseconds { get; private set; }
    public int AttemptNumber { get; private set; }
    public event Action? Changed;

    public DemoSession(TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        Apply([0x5A, 0x3A]);
        Apply([0xA1]);
        Apply([0xAE]);
        Apply([0xAD]);
        Apply([0xA3]);
        Apply([0xA6]);
        Apply([0xA9]);
        Apply([0xAA]);
        Apply([0xD0]);
    }

    /// <summary>Only a completed, verified one-attack pair has an overall result. Both sides match on a tie.</summary>
    public bool IsResultSide(AttackSide side) =>
        Phase == AttemptPhase.Complete && Configuration?.Mode == LaneMode.OneAttack &&
        LeftMilliseconds is int left && RightMilliseconds is int right &&
        (side == AttackSide.Left ? left >= right : side == AttackSide.Right && right >= left);

    /// <summary>Read-only display estimate based on monotonic PC time; never records a result.</summary>
    public TimingSnapshot GetTimingSnapshot()
    {
        if (phaseStarted is not long started) return default;
        var elapsed = clock.GetElapsedTime(started);
        if (Phase == AttemptPhase.Preparation && preparationDurationSeconds is int duration)
        {
            int remaining = (int)Math.Ceiling(Math.Max(0, duration - elapsed.TotalSeconds));
            return new(remaining, null, false);
        }
        if (Phase == AttemptPhase.Running)
        {
            int ms = (int)Math.Clamp(elapsed.TotalMilliseconds, 0, int.MaxValue);
            return new(null, ms, elapsed < TimeSpan.FromSeconds(1.2));
        }
        return default;
    }

    /// <summary>Applies an already-delimited captured message, not an arbitrary stream fragment.</summary>
    public void Apply(ReadOnlySpan<byte> message)
    {
        if (message.IsEmpty) return;
        string description = "Neznámá zpráva";
        if (Lcd466Decoder.TryDecodeConfiguration(message, out var config))
        {
            Configuration = config;
            description = "Konfigurace časomíry";
        }
        else if (Lcd466Decoder.TryDecodeOneAttackResult(message, Configuration?.Mode, out var result))
        {
            description = result.Side == AttackSide.Left ? "Výsledek levého proudu" : "Výsledek pravého proudu";
            if (Phase == AttemptPhase.Running)
            {
                if (result.Side == AttackSide.Left) LeftMilliseconds ??= result.Milliseconds;
                else RightMilliseconds ??= result.Milliseconds;
                if (LeftMilliseconds is int left && RightMilliseconds is int right)
                {
                    Phase = AttemptPhase.Complete;
                    phaseStarted = null;
                    history.Add(new(AttemptNumber, left, right, clock.GetLocalNow()));
                }
            }
        }
        else if (message.Length == 1)
        {
            byte b = message[0];
            if (Lcd466Decoder.TryDecodeTargetStatus(b, out var targets))
            {
                Targets = targets;
                description = "Stav terčů";
            }
            else if (Lcd466Decoder.DecodeSwitchingTargets(b) is bool switching)
            {
                SwitchingTargets = switching;
                description = "Typ terčů";
            }
            else if (Lcd466Decoder.DecodeTargetTime(b) is bool targetTime)
            {
                TargetTime = targetTime;
                description = "Čas na terči";
            }
            else if (b == 0xAA)
            {
                ClearAttempt();
                Phase = AttemptPhase.Ready;
                description = "Reset";
            }
            else if (b == 0xAB)
            {
                ClearAttempt();
                AttemptNumber++;
                Phase = AttemptPhase.Running;
                phaseStarted = clock.GetTimestamp();
                description = "Start měření";
            }
            else if (b == 0x55)
            {
                ClearAttempt();
                Phase = AttemptPhase.Preparation;
                phaseStarted = clock.GetTimestamp();
                preparationDurationSeconds = Configuration?.PreparationSeconds;
                description = "Start přípravy";
            }
        }
        events.Add(new(clock.GetLocalNow(), description, Convert.ToHexString(message.ToArray())));
        if (events.Count > 500) events.RemoveAt(0);
        Changed?.Invoke();
    }

    private void ClearAttempt()
    {
        phaseStarted = null;
        preparationDurationSeconds = null;
        LeftMilliseconds = null;
        RightMilliseconds = null;
    }
}
