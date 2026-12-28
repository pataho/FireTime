using FireTime.Protocol;

namespace FireTime.Core;

public enum AttemptPhase { Ready, Preparation, Running, Complete }
public sealed record SessionEvent(DateTimeOffset Timestamp, string Description, string Hex);
public sealed record CompletedAttempt(int Number, int LeftMilliseconds, int RightMilliseconds, DateTimeOffset FinishedAt);

/// <summary>In-memory replay of observed LV 4.70 messages. Never opens a device or produces official results.</summary>
public sealed class DemoSession
{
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

    public DemoSession()
    {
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
                    history.Add(new(AttemptNumber, left, right, DateTimeOffset.Now));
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
                description = "Start měření";
            }
            else if (b == 0x55)
            {
                ClearAttempt();
                Phase = AttemptPhase.Preparation;
                description = "Start přípravy";
            }
        }
        events.Add(new(DateTimeOffset.Now, description, Convert.ToHexString(message.ToArray())));
        if (events.Count > 500) events.RemoveAt(0);
        Changed?.Invoke();
    }

    private void ClearAttempt()
    {
        LeftMilliseconds = null;
        RightMilliseconds = null;
    }
}
