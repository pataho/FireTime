// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Protocol;

namespace FireTime.Core;

public enum AttemptPhase { Unknown, Ready, Preparation, Running, Complete, DataError, Recall }
public enum DeviceConnection { Disconnected, Opening, WaitingForConfiguration, Connected, Faulted }
public sealed record SessionEvent(DateTimeOffset Timestamp, string Description, string Hex);
public sealed record CompletedAttempt(int Number, int Lane, int LeftMilliseconds, int RightMilliseconds, DateTimeOffset FinishedAt)
{
    public int ResultMilliseconds => Math.Max(LeftMilliseconds, RightMilliseconds);
}

/// <summary>PC-derived timing estimates, separate from the captured result fields.</summary>
public readonly record struct TimingSnapshot(int? PreparationRemainingSeconds, int? ElapsedMilliseconds, bool StartHighlight)
{
    public bool PreparationEndingSoon => PreparationRemainingSeconds is >= 0 and < 30;
}

/// <summary>UI-thread-owned session; device input and simulation are explicitly separated.</summary>
public class TimingSession
{
    private readonly TimeProvider clock;
    private TimingDeviceProfile profile = TimingDeviceProfiles.Lv470;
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
    /// <summary>Observed unintended target-time byte, retained only for the current valid configuration.</summary>
    public byte? TargetTimeAnomaly { get; private set; }
    public int? TargetLedCount { get; private set; }
    public bool? FinalTimeFlashes { get; private set; }
    public InfoDisplayMode? InfoDisplay { get; private set; }
    public bool? BottomRowTime { get; private set; }
    public AttemptPhase Phase { get; private set; } = AttemptPhase.Unknown;
    public bool IsSimulation { get; }
    public DeviceConnection Connection { get; private set; }
    public string? ConnectionError { get; private set; }
    public string? UnknownCommunicationHex { get; private set; }
    public DateTimeOffset? LastReceivedAt { get; private set; }
    public int? LeftMilliseconds { get; private set; }
    public int? RightMilliseconds { get; private set; }
    public int AttemptNumber { get; private set; }
    private int attemptSequence;
    public bool CanManageHistory => Phase is AttemptPhase.Unknown or AttemptPhase.Ready or AttemptPhase.Complete;
    public int? ActiveLane { get; private set; }
    private AttackSide? firstSide;
    private CompletedAttempt? lastCapturedAttempt;
    private AttackSide? lastCapturedFirstSide;
    public event Action? Changed;

    public TimingSession(bool simulation, TimeProvider? clock = null, IReadOnlyList<CompletedAttempt>? restoredHistory = null)
    {
        this.clock = clock ?? TimeProvider.System;
        IsSimulation = simulation;
        if (!simulation)
        {
            if (restoredHistory is not null)
            {
                history.AddRange(restoredHistory);
                AttemptNumber = attemptSequence = history.Count == 0 ? 0 : history.Max(a => a.Number);
            }
            return;
        }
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

    /// <summary>Forget completed attempts without changing the physical timing phase.
    /// The caller must commit durable storage first. The next start is attempt one.</summary>
    public bool TryClearHistory()
    {
        if (!CanManageHistory) return false;
        history.Clear();
        attemptSequence = 0;
        // A physically completed attempt remains on the dashboard until a timer event clears it.
        if (Phase != AttemptPhase.Complete) AttemptNumber = 0;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Only a completed, verified one-attack pair has an overall result. Both sides match on a tie.</summary>
    public bool IsResultSide(AttackSide side) =>
        (Phase is AttemptPhase.Complete or AttemptPhase.Recall) && Configuration?.Mode == LaneMode.OneAttack &&
        LeftMilliseconds is int left && RightMilliseconds is int right &&
        (side == AttackSide.Left ? left >= right : side == AttackSide.Right && right >= left);

    /// <summary>Virtual external display label. Physical display behavior is pending validation.</summary>
    public string? ExternalDisplayLabel(AttackSide side)
    {
        if (InfoDisplay is null) return null;
        if (InfoDisplay == InfoDisplayMode.SideAndOverall && Phase == AttemptPhase.Complete &&
            firstSide is AttackSide first && first != side && IsResultSide(side))
            return "C";
        return side == AttackSide.Left ? "L" : "P";
    }

    /// <summary>Read-only display estimate based on monotonic PC time; never records a result.</summary>
    public TimingSnapshot GetTimingSnapshot()
    {
        if (phaseStarted is not long started) return default;
        var elapsed = clock.GetElapsedTime(started);
        if (Phase == AttemptPhase.Preparation && preparationDurationSeconds is int duration)
        {
            // LV 4.70 shows one second less than the configured duration immediately.
            int remaining = (int)Math.Max(0, duration - profile.PreparationOffsetSeconds - Math.Floor(elapsed.TotalSeconds));
            return new(remaining, null, false);
        }
        if (Phase == AttemptPhase.Running)
        {
            // Match the physical timer's maximum without synthesizing a completed result.
            int ms = (int)Math.Clamp(elapsed.TotalMilliseconds, 0, profile.MaximumElapsedMilliseconds);
            return new(null, ms, elapsed < TimeSpan.FromSeconds(1.2));
        }
        return default;
    }

    public void BeginConnection(TimingDeviceProfile? selectedProfile = null)
    {
        if (IsSimulation) throw new InvalidOperationException("Simulation cannot open a port.");
        profile = selectedProfile ?? TimingDeviceProfiles.Lv470;
        InvalidateCurrent();
        LastReceivedAt = null;
        ConnectionError = null;
        UnknownCommunicationHex = null;
        Connection = DeviceConnection.Opening;
        Changed?.Invoke();
    }

    public void PortOpened()
    {
        if (Connection != DeviceConnection.Opening) return;
        Connection = DeviceConnection.WaitingForConfiguration;
        Changed?.Invoke();
    }

    public void Disconnect(string? error = null)
    {
        if (IsSimulation) return;
        InvalidateCurrent();
        ConnectionError = error;
        Connection = error is null ? DeviceConnection.Disconnected : DeviceConnection.Faulted;
        if (error is not null) Log([], $"Chyba sériového portu: {error}");
        Changed?.Invoke();
    }

    public void Receive(IReadOnlyList<TimingMessage> messages)
    {
        if (IsSimulation || Connection is not (DeviceConnection.WaitingForConfiguration or DeviceConnection.Connected)) return;
        foreach (var message in messages)
        {
            LastReceivedAt = clock.GetLocalNow();
            bool recognizableBeforeSync = Connection == DeviceConnection.WaitingForConfiguration &&
                message.Kind == TimingMessageKind.RecognizableTime;
            if (!recognizableBeforeSync && message.Kind is (TimingMessageKind.Unknown or TimingMessageKind.RecognizableTime
                or TimingMessageKind.InvalidConfiguration or TimingMessageKind.InvalidResult))
                UnknownCommunicationHex = Convert.ToHexString(message.Bytes);

            if (message.Kind == TimingMessageKind.Configuration && message.Settings is { } settings)
            {
                InvalidateCurrent();
                Configuration = settings.Configuration;
                SwitchingTargets = settings.SwitchingTargets;
                TargetTime = settings.TargetTime;
                TargetTimeAnomaly = settings.TargetTimeAnomaly;
                TargetLedCount = settings.TargetLedCount;
                FinalTimeFlashes = settings.FinalTimeFlashes;
                InfoDisplay = settings.InfoDisplay;
                BottomRowTime = settings.BottomRowTime;
                Connection = DeviceConnection.Connected;
                Log(message.Bytes, TargetTimeAnomaly is byte unexpected
                    ? $"Konfigurace {profile.DisplayName} – nestandardní hodnota nastavení času na terči (0x{unexpected:X2})"
                    : $"Konfigurace {profile.DisplayName}");
            }
            else if (message.Kind == TimingMessageKind.InvalidConfiguration)
            {
                InvalidateCurrent();
                Connection = DeviceConnection.WaitingForConfiguration;
                Log(message.Bytes, "Neúplná nebo neznámá struktura – čeká na konfiguraci");
            }
            else if (message.Kind == TimingMessageKind.InvalidResult)
            {
                if (Connection == DeviceConnection.Connected && Phase == AttemptPhase.Running)
                    MarkDataError();
                Log(message.Bytes, "Neplatná nebo neúplná zpráva výsledku");
            }
            else if (Connection == DeviceConnection.Connected)
            {
                string description = ApplyDomainEvent(message.Kind, message.Result, message.Targets);
                if (description == "Neznámá zpráva")
                    UnknownCommunicationHex = Convert.ToHexString(message.Bytes);
                Log(message.Bytes, description);
            }
            else Log(message.Bytes, "Data před synchronizací");
        }
        Changed?.Invoke();
    }

    private void InvalidateCurrent()
    {
        ClearAttempt();
        lastCapturedAttempt = null;
        lastCapturedFirstSide = null;
        Configuration = null;
        Targets = null;
        SwitchingTargets = null;
        TargetTime = null;
        TargetTimeAnomaly = null;
        TargetLedCount = null;
        FinalTimeFlashes = null;
        InfoDisplay = null;
        BottomRowTime = null;
        Phase = AttemptPhase.Unknown;
    }

    /// <summary>Applies an already-delimited simulated message. Live input uses Receive exclusively.</summary>
    public void Apply(ReadOnlySpan<byte> message)
    {
        if (!IsSimulation) throw new InvalidOperationException("Cannot inject simulation messages into a live session.");
        ApplyMessage(message);
        Changed?.Invoke();
    }

    private void ApplyMessage(ReadOnlySpan<byte> message)
    {
        if (message.IsEmpty) return;
        string description = "Neznámá zpráva";
        if (Lv470Decoder.TryDecodeConfiguration(message, out var config))
        {
            Configuration = config;
            description = "Konfigurace časomíry";
        }
        else if (Lv470Decoder.TryDecodeOneAttackResult(message, Configuration?.Mode, out var result))
        {
            description = ApplyAttackResult(result);
        }
        else if (message.Length == 1)
        {
            byte b = message[0];
            if ((IsSimulation || Configuration?.Mode == LaneMode.OneAttack) && Lv470Decoder.TryDecodeTargetStatus(b, out var targets))
            {
                description = ApplyDomainEvent(TimingMessageKind.Targets, targets: targets);
            }
            else if (Lv470Decoder.DecodeSwitchingTargets(b) is bool switching)
            {
                SwitchingTargets = switching;
                description = "Typ terčů";
            }
            else if (Lv470Decoder.DecodeTargetTime(b) is bool targetTime)
            {
                TargetTime = targetTime;
                TargetTimeAnomaly = null;
                description = "Čas na terči";
            }
            // The simulation uses delimited setting bytes. Live input accepts these only in a verified configuration burst.
            else if (IsSimulation && Lv470Decoder.DecodeTargetLedCount(b) is int leds)
            {
                TargetLedCount = leds;
                description = "Počet LED terče";
            }
            else if (IsSimulation && Lv470Decoder.DecodeFinalTimeFlashes(b) is bool flashes)
            {
                FinalTimeFlashes = flashes;
                description = "Čas konec bliká";
            }
            else if (IsSimulation && Lv470Decoder.DecodeInfoDisplay(b) is InfoDisplayMode display)
            {
                InfoDisplay = display;
                description = "Info displej";
            }
            else if (IsSimulation && Lv470Decoder.DecodeBottomRowTime(b) is bool bottom)
            {
                BottomRowTime = bottom;
                description = "Čas spodní řádek";
            }
            else description = ApplyDomainEvent(b switch
            {
                0xA5 => TimingMessageKind.Recall,
                0xAA => TimingMessageKind.Reset,
                0xAB => TimingMessageKind.Start,
                0x55 => TimingMessageKind.Preparation,
                _ => TimingMessageKind.Unknown
            });
        }
        if (!IsSimulation && description == "Neznámá zpráva")
            UnknownCommunicationHex = Convert.ToHexString(message);
        Log(message, description);
    }

    private string ApplyDomainEvent(TimingMessageKind kind, AttackResult? result = null, TargetStatus? targets = null)
    {
        if (kind == TimingMessageKind.AttackResult && Configuration?.Mode == LaneMode.OneAttack && result is { } attack)
            return ApplyAttackResult(attack);
        if (kind == TimingMessageKind.Targets && targets is { } target)
        {
            Targets = target;
            var errors = new List<string>(4);
            if (target.L1Error) errors.Add("L1");
            if (target.P1Error) errors.Add("P1");
            if (target.L2Error) errors.Add("L2");
            if (target.P2Error) errors.Add("P2");
            return errors.Count == 0 ? "Stav terčů – vše připraveno" : $"Stav terčů – chyba: {string.Join(", ", errors)}";
        }
        if (kind == TimingMessageKind.Recall)
        {
            ClearAttempt();
            Phase = AttemptPhase.Recall;
            if (Configuration?.Mode == LaneMode.OneAttack && lastCapturedAttempt is { } recalled)
            {
                AttemptNumber = recalled.Number;
                ActiveLane = recalled.Lane;
                LeftMilliseconds = recalled.LeftMilliseconds;
                RightMilliseconds = recalled.RightMilliseconds;
                firstSide = lastCapturedFirstSide;
            }
            return "Vyvolání posledních časů";
        }
        if (kind == TimingMessageKind.Reset)
        {
            ClearAttempt();
            Phase = AttemptPhase.Ready;
            return "Reset";
        }
        if (kind == TimingMessageKind.Start)
        {
            ClearAttempt();
            lastCapturedAttempt = null;
            lastCapturedFirstSide = null;
            AttemptNumber = ++attemptSequence;
            Phase = AttemptPhase.Running;
            phaseStarted = clock.GetTimestamp();
            return "Start měření";
        }
        if (kind == TimingMessageKind.Preparation)
        {
            ClearAttempt();
            Phase = AttemptPhase.Preparation;
            phaseStarted = clock.GetTimestamp();
            preparationDurationSeconds = Configuration?.PreparationSeconds;
            return "Start přípravy";
        }
        return "Neznámá zpráva";
    }

    private string ApplyAttackResult(AttackResult result)
    {
        string label = result.FirstSide switch
        {
            AttackSide.Left => $"První terč L{result.Lane}",
            AttackSide.Right => $"První terč P{result.Lane}",
            _ => $"Výsledný čas – dráha {result.Lane}"
        };
        if (Phase != AttemptPhase.Running) return label + " (mimo měření)";
        // In one-attack mode, the first observed target selects a single lane.
        if (ActiveLane is int lane && lane != result.Lane)
            return label + " (jiná dráha – ignorováno)";
        if (result.FirstSide is AttackSide side)
        {
            if (firstSide is AttackSide previousSide)
            {
                int? previousTime = previousSide == AttackSide.Left ? LeftMilliseconds : RightMilliseconds;
                if (previousSide == side && previousTime == result.Milliseconds)
                    return label + " (opakovaná zpráva)";
                MarkDataError();
                return label + " (rozpor s prvním terčem)";
            }
            ActiveLane = result.Lane;
            firstSide = side;
            if (side == AttackSide.Left) LeftMilliseconds = result.Milliseconds;
            else RightMilliseconds = result.Milliseconds;
            return label;
        }

        // IDs 02 and 05 carry the final time, not an absolute side. Never guess
        // a missing first side or assign a final time that predates the first.
        if (ActiveLane is null || firstSide is not AttackSide first ||
            (first == AttackSide.Left ? LeftMilliseconds : RightMilliseconds) is not int firstTime ||
            result.Milliseconds < firstTime)
        {
            MarkDataError();
            return label + " (chybí nebo nesouhlasí první čas)";
        }
        if (first == AttackSide.Left) RightMilliseconds = result.Milliseconds;
        else LeftMilliseconds = result.Milliseconds;
        Phase = AttemptPhase.Complete;
        phaseStarted = null;
        var completed = new CompletedAttempt(AttemptNumber, result.Lane, LeftMilliseconds!.Value, RightMilliseconds!.Value, clock.GetLocalNow());
        lastCapturedAttempt = completed;
        lastCapturedFirstSide = firstSide;
        history.Add(completed);
        return label;
    }

    private void MarkDataError()
    {
        Phase = AttemptPhase.DataError;
        phaseStarted = null;
    }

    private void Log(ReadOnlySpan<byte> message, string description)
    {
        events.Add(new(clock.GetLocalNow(), description, Convert.ToHexString(message)));
        if (events.Count > 500) events.RemoveAt(0);
    }

    private void ClearAttempt()
    {
        AttemptNumber = attemptSequence;
        phaseStarted = null;
        preparationDurationSeconds = null;
        ActiveLane = null;
        firstSide = null;
        LeftMilliseconds = null;
        RightMilliseconds = null;
    }
}
