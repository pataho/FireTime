// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Protocol;

namespace FireTime.Core;

public enum AttemptPhase { Unknown, Ready, Preparation, Running, Complete, DataError, Recall }
public enum DeviceConnection { Disconnected, Opening, WaitingForConfiguration, Connected, Faulted }
public sealed record SessionEvent(DateTimeOffset Timestamp, string Description, string Hex, DiagnosticMessage? Message = null)
{
    public string LocalizedDescription(UiText text) => Message?.Render(text) ?? text.Translate(Description);
}
public sealed record LaneMeasurement(int Lane, int? LeftMilliseconds, int? RightMilliseconds, int? RelayMilliseconds)
{
    public int? ResultMilliseconds => RelayMilliseconds ??
        (LeftMilliseconds is int left && RightMilliseconds is int right ? Math.Max(left, right) : null);
}
public sealed record CompletedAttempt(int Number, int Lane, int? LeftMilliseconds, int? RightMilliseconds, DateTimeOffset FinishedAt,
    LaneMode Mode = LaneMode.OneAttack, LaneMeasurement[]? LaneResults = null, string? Label = null,
    string? DeviceProfileId = null, string? DeviceModel = null, bool IsPartial = false)
{
    public int ResultMilliseconds => LaneResults is { Length: > 0 } lanes
        ? lanes.Min(lane => lane.ResultMilliseconds!.Value)
        : Math.Max(LeftMilliseconds!.Value, RightMilliseconds!.Value);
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
    private TimingDeviceProfile profile = TimingDeviceProfiles.Default;
    public TimingDeviceProfile DeviceProfile => profile;
    public TimingDeviceCapabilities Capabilities => profile.Capabilities;
    public TimingModeDefinition? MeasurementMode => TimingModes.Find(Configuration?.Mode);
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
    /// <summary>Display-only snapshot, never a live measurement or hardware recall.</summary>
    public CompletedAttempt? DisconnectedResult { get; private set; }
    public string? UnknownCommunicationHex { get; private set; }
    public DateTimeOffset? LastReceivedAt { get; private set; }
    public int? LeftMilliseconds { get; private set; }
    public int? RightMilliseconds { get; private set; }
    public const int MaxAttemptLabelLength = 80;
    public string NextAttemptLabel { get; private set; } = "";
    public string? CurrentAttemptLabel { get; private set; }
    public int AttemptNumber { get; private set; }

    /// <summary>Local metadata only; consumed at the next start, not transmitted to the timing device.</summary>
    public void SetNextAttemptLabel(string? value)
    {
        if (Phase == AttemptPhase.Running) return;
        NextAttemptLabel = new string((value ?? "").Where(c => !char.IsControl(c)).Take(MaxAttemptLabelLength).ToArray());
    }
    private int attemptSequence;
    public bool CanManageHistory => Phase is AttemptPhase.Unknown or AttemptPhase.Ready or AttemptPhase.Complete;
    public int? ActiveLane { get; private set; }
    private AttackSide? firstSide;
    private bool? usesAbsoluteSides;
    private readonly Dictionary<int, LaneMeasurement> laneMeasurements = [];
    private readonly Dictionary<int, AttackSide> laneFirstSides = [];
    public IReadOnlyList<LaneMeasurement> LaneMeasurements => laneMeasurements.Values.OrderBy(lane => lane.Lane).ToArray();
    public LaneMeasurement GetLaneMeasurement(int lane) => laneMeasurements.GetValueOrDefault(lane) ?? new(lane, null, null, null);
    public bool IsRelayResult(int lane) => GetLaneMeasurement(lane).RelayMilliseconds.HasValue &&
        Phase is (AttemptPhase.Running or AttemptPhase.Complete or AttemptPhase.Recall);

    public bool IsMultiAttackResultSide(int lane, AttackSide side)
    {
        var measurement = GetLaneMeasurement(lane);
        return Phase is (AttemptPhase.Running or AttemptPhase.Complete or AttemptPhase.Recall) && measurement.ResultMilliseconds is int result &&
            (side == AttackSide.Left ? measurement.LeftMilliseconds : measurement.RightMilliseconds) == result;
    }
    private CompletedAttempt? lastCapturedAttempt;
    private AttackSide? lastCapturedFirstSide;
    public event Action? Changed;

    public TimingSession(bool simulation, TimeProvider? clock = null, IReadOnlyList<CompletedAttempt>? restoredHistory = null, int restoredSequence = 0)
    {
        this.clock = clock ?? TimeProvider.System;
        IsSimulation = simulation;
        if (!simulation)
        {
            if (restoredHistory is not null)
            {
                history.AddRange(restoredHistory);
                AttemptNumber = attemptSequence = Math.Max(restoredSequence, history.Count == 0 ? 0 : history.Max(a => a.Number));
            }
            return;
        }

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

    /// <summary>Remove one exact history record after durable commit. Recall is independent of history.</summary>
    public bool TryDeleteAttempt(CompletedAttempt expected, Func<IReadOnlyList<CompletedAttempt>, bool>? persist = null)
    {
        if (!CanManageHistory || (!IsSimulation && persist is null)) return false;
        int index = history.FindIndex(attempt => ReferenceEquals(attempt, expected));
        if (index < 0) return false;
        var proposed = history.Where((_, i) => i != index).ToArray();
        if (!IsSimulation && !persist!(proposed)) return false;
        history.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Validate local team/attempt metadata. Blank means no label; captured fields never change.</summary>
    public static bool TryNormalizeAttemptLabel(string? value, out string? normalized)
    {
        normalized = null;
        if (value is null) return true;
        if (value.Length > MaxAttemptLabelLength || value.Any(char.IsControl)) return false;
        string trimmed = value.Trim();
        normalized = trimmed.Length == 0 ? null : trimmed;
        return true;
    }

    /// <summary>Relabel one existing completed record. For live history the caller must commit the proposed
    /// history durably before any in-memory change. The expected object prevents stale-dialog edits.</summary>
    public bool TryChangeAttemptLabel(CompletedAttempt expected, string? value,
        Func<IReadOnlyList<CompletedAttempt>, bool>? persist = null)
    {
        if (!CanManageHistory || (!IsSimulation && persist is null) ||
            !TryNormalizeAttemptLabel(value, out var label)) return false;
        int index = history.FindIndex(attempt => ReferenceEquals(attempt, expected));
        if (index < 0) return false;
        if (expected.Label == label) return true;
        var replacement = expected with { Label = label };
        var proposed = history.ToArray();
        proposed[index] = replacement;
        if (!IsSimulation && !persist!(proposed)) return false;

        history[index] = replacement;
        if (ReferenceEquals(lastCapturedAttempt, expected))
        {
            lastCapturedAttempt = replacement;
            if (Phase is AttemptPhase.Complete or AttemptPhase.Recall)
                CurrentAttemptLabel = label;
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Only a completed, verified one-attack pair has an overall result. Both sides match on a tie.</summary>
    public bool IsResultSide(AttackSide side) =>
        (Phase is AttemptPhase.Complete or AttemptPhase.Recall) && MeasurementMode?.SelectLaneOnFirstResult == true &&
        LeftMilliseconds is int left && RightMilliseconds is int right &&
        (side == AttackSide.Left ? left >= right : side == AttackSide.Right && right >= left);

    /// <summary>Virtual external display label. Physical display behavior is pending validation.</summary>
    public string? ExternalDisplayLabel(AttackSide side)
    {
        if (InfoDisplay is null || Capabilities.DisplayLabels is not { } labels) return null;
        if (InfoDisplay == InfoDisplayMode.SideAndOverall && Phase == AttemptPhase.Complete &&
            firstSide is AttackSide first && first != side && IsResultSide(side))
            return labels.Overall;
        return side == AttackSide.Left ? labels.Left : labels.Right;
    }

    /// <summary>Read-only display estimate based on monotonic PC time; never records a result.</summary>
    public TimingSnapshot GetTimingSnapshot()
    {
        if (phaseStarted is not long started) return default;
        var elapsed = clock.GetElapsedTime(started);
        if (Phase == AttemptPhase.Preparation && preparationDurationSeconds is int duration)
        {
            // Apply the selected profile’s countdown display offset.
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
        profile = selectedProfile ?? TimingDeviceProfiles.Default;
        DisconnectedResult = null;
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
        // A completed capture can remain readable after transport loss, without
        // retaining configuration, running estimates or the hardware recall cache.
        if (Connection == DeviceConnection.Connected)
            DisconnectedResult = lastCapturedAttempt is { IsPartial: false } completed &&
                Phase is (AttemptPhase.Complete or AttemptPhase.Ready or AttemptPhase.Recall)
                ? completed : null;
        InvalidateCurrent();
        ConnectionError = error;
        Connection = error is null ? DeviceConnection.Disconnected : DeviceConnection.Faulted;
        if (error is not null) Log([], DiagnosticMessage.F($"Chyba sériového portu: {error}"));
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

            if (message.Kind == TimingMessageKind.Configuration && message.Settings is { } settings &&
                AcceptsConfiguration(settings.Configuration))
            {
                DisconnectedResult = null;
                ApplyConfiguration(settings);
                Connection = DeviceConnection.Connected;
                Log(message.Bytes, TargetTimeAnomaly is byte unexpected
                    ? DiagnosticMessage.F($"Konfigurace {profile.DisplayName} – nestandardní hodnota nastavení času na terči (0x{unexpected:X2})")
                    : DiagnosticMessage.F($"Konfigurace {profile.DisplayName}"));
            }
            else if (message.Kind is TimingMessageKind.InvalidConfiguration or TimingMessageKind.Configuration)
            {
                InvalidateCurrent();
                UnknownCommunicationHex = Convert.ToHexString(message.Bytes);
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
                DiagnosticMessage description = ApplyDomainEvent(message.Kind, message.Result, message.Targets, message.Relay, message.Side);
                if (description.Source == "Neznámá zpráva")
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

    private bool AcceptsConfiguration(TimerConfiguration configuration) =>
        Capabilities.Supports(configuration.Mode) && TimingModes.Find(configuration.Mode) is not null &&
        configuration.PreparationSeconds >= 0;

    private void ApplyConfiguration(TimingSettings settings)
    {
        InvalidateCurrent();
        Configuration = settings.Configuration;
        SwitchingTargets = Capabilities.HasSetting(DeviceSetting.SwitchingTargets) ? settings.SwitchingTargets : null;
        TargetTime = Capabilities.HasSetting(DeviceSetting.TargetTime) ? settings.TargetTime : null;
        TargetTimeAnomaly = Capabilities.HasSetting(DeviceSetting.TargetTime) ? settings.TargetTimeAnomaly : null;
        TargetLedCount = Capabilities.HasSetting(DeviceSetting.TargetLedCount) ? settings.TargetLedCount : null;
        FinalTimeFlashes = Capabilities.HasSetting(DeviceSetting.FinalTimeFlashes) ? settings.FinalTimeFlashes : null;
        InfoDisplay = Capabilities.HasSetting(DeviceSetting.InfoDisplay) ? settings.InfoDisplay : null;
        BottomRowTime = Capabilities.HasSetting(DeviceSetting.BottomRowTime) ? settings.BottomRowTime : null;
    }

    /// <summary>Simulations use the same domain events but cannot inject live data.</summary>
    protected void ApplySimulation(TimingMessage message)
    {
        if (!IsSimulation) throw new InvalidOperationException("Cannot inject simulation messages into a live session.");
        if (message.Kind == TimingMessageKind.Configuration && message.Settings is { } settings && AcceptsConfiguration(settings.Configuration))
        {
            ApplyConfiguration(settings);
            Log(message.Bytes, "Konfigurace časomíry");
        }
        else Log(message.Bytes, ApplyDomainEvent(message.Kind, message.Result, message.Targets, message.Relay, message.Side));
        Changed?.Invoke();
    }

    private DiagnosticMessage ApplyDomainEvent(TimingMessageKind kind, AttackResult? result = null, TargetStatus? targets = null, RelayResult? relay = null, SideResult? sideResult = null)
    {
        var mode = MeasurementMode;
        if (kind is TimingMessageKind.AttackResult or TimingMessageKind.SideResult or TimingMessageKind.RelayResult)
        {
            if (Phase == AttemptPhase.Running)
            {
                int? lane = kind switch
                {
                    TimingMessageKind.AttackResult => result?.Lane,
                    TimingMessageKind.SideResult => sideResult?.Lane,
                    _ => relay?.Lane
                };
                int? milliseconds = kind switch
                {
                    TimingMessageKind.AttackResult => result?.Milliseconds,
                    TimingMessageKind.SideResult => sideResult?.Milliseconds,
                    _ => relay?.Milliseconds
                };
                if (mode is null || lane is not int capturedLane || !mode.ContainsLane(capturedLane) ||
                    milliseconds is not int capturedTime || capturedTime < 0 ||
                    capturedTime > Capabilities.MaximumResultMilliseconds || capturedTime > TimingModes.MaximumSupportedMilliseconds ||
                    (kind == TimingMessageKind.RelayResult) != (mode.Kind == MeasurementKind.IndependentLanes) ||
                    (result?.FirstSide is AttackSide first && !Enum.IsDefined(first)) ||
                    (sideResult is { } absoluteResult && !Enum.IsDefined(absoluteResult.Side)))
                {
                    MarkDataError();
                    return "Neplatná zpráva výsledku";
                }
                if (kind != TimingMessageKind.RelayResult)
                {
                    bool absolute = kind == TimingMessageKind.SideResult;
                    if (usesAbsoluteSides is bool previous && previous != absolute)
                    {
                        MarkDataError();
                        return "Rozpor ve formátu výsledku";
                    }
                    usesAbsoluteSides = absolute;
                }
            }
            if (kind == TimingMessageKind.AttackResult && result is { } attack && mode?.Kind == MeasurementKind.Attack)
                return mode.SelectLaneOnFirstResult ? ApplyAttackResult(attack) : ApplyMultiAttackResult(attack);
            if (kind == TimingMessageKind.SideResult && sideResult is { } side && mode?.Kind == MeasurementKind.Attack)
                return ApplyAbsoluteSideResult(side, mode);
            if (kind == TimingMessageKind.RelayResult && relay is { } relayResult && mode?.Kind == MeasurementKind.IndependentLanes)
                return ApplyRelayResult(relayResult);
        }
        if (kind == TimingMessageKind.Targets && Capabilities.TargetStatus && targets is { } target)
        {
            int count = mode?.RelayLaneCount ?? 0;
            if (count > 0)
                target = new(target.L1Error, count >= 2 && target.P1Error,
                    count >= 3 && target.L2Error, count >= 4 && target.P2Error);
            Targets = target;
            var errors = new List<string>(4);
            if (target.L1Error) errors.Add("L1");
            if (target.P1Error) errors.Add("P1");
            if (target.L2Error) errors.Add("L2");
            if (target.P2Error) errors.Add("P2");
            return errors.Count == 0 ? "Stav terčů – vše připraveno" : DiagnosticMessage.F($"Stav terčů – chyba: {string.Join(", ", errors)}");
        }
        if (kind == TimingMessageKind.Recall && Capabilities.Recall && mode is not null)
        {
            ClearAttempt();
            Phase = AttemptPhase.Recall;
            if (lastCapturedAttempt is { } recalled && recalled.Mode == Configuration?.Mode)
            {
                AttemptNumber = recalled.Number;
                CurrentAttemptLabel = recalled.Label;
                ActiveLane = TimingModes.Find(recalled.Mode)?.SelectLaneOnFirstResult == true ? recalled.Lane : null;
                if (recalled.LaneResults is { } lanes)
                    foreach (var lane in lanes) laneMeasurements[lane.Lane] = lane;
                LeftMilliseconds = recalled.LeftMilliseconds;
                RightMilliseconds = recalled.RightMilliseconds;
                firstSide = lastCapturedFirstSide;
            }
            return "Vyvolání posledních časů";
        }
        if (kind == TimingMessageKind.Reset)
        {
            // An explicit reset terminates the current run. Only independent, fully captured
            // lane results are official; do not populate the hardware recall cache.
            if (Phase == AttemptPhase.Running && mode is { SelectLaneOnFirstResult: false, RequiredResults: > 1 })
            {
                var completedLanes = LaneMeasurements.Where(lane => lane.ResultMilliseconds.HasValue).ToArray();
                if (completedLanes.Length > 0 && completedLanes.Length < mode.RequiredResults)
                    history.Add(new CompletedAttempt(AttemptNumber, 0, null, null, clock.GetLocalNow(),
                        Configuration!.Value.Mode, completedLanes, CurrentAttemptLabel, profile.Id, profile.DisplayName, IsPartial: true));
            }
            ClearAttempt();
            Phase = AttemptPhase.Ready;
            return "Reset";
        }
        if (kind == TimingMessageKind.Start && mode is not null)
        {
            ClearAttempt();
            lastCapturedAttempt = null;
            lastCapturedFirstSide = null;
            AttemptNumber = ++attemptSequence;
            string label = NextAttemptLabel.Trim();
            CurrentAttemptLabel = label.Length > 0 ? label : null;
            NextAttemptLabel = "";
            Phase = AttemptPhase.Running;
            phaseStarted = clock.GetTimestamp();
            return "Start měření";
        }
        if (kind == TimingMessageKind.Preparation && Capabilities.Preparation && mode is not null)
        {
            ClearAttempt();
            Phase = AttemptPhase.Preparation;
            phaseStarted = clock.GetTimestamp();
            preparationDurationSeconds = Configuration?.PreparationSeconds;
            return "Start přípravy";
        }
        return "Neznámá zpráva";
    }

    private DiagnosticMessage ApplyAttackResult(AttackResult result)
    {
        DiagnosticMessage label = result.FirstSide switch
        {
            AttackSide.Left => DiagnosticMessage.F($"První terč L{result.Lane}"),
            AttackSide.Right => DiagnosticMessage.F($"První terč P{result.Lane}"),
            _ => DiagnosticMessage.F($"Výsledný čas – dráha {result.Lane}")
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
        CompleteSingle(result.Lane);
        return label;
    }

    private void CompleteSingle(int lane)
    {
        Phase = AttemptPhase.Complete;
        phaseStarted = null;
        var completed = new CompletedAttempt(AttemptNumber, lane, LeftMilliseconds!.Value, RightMilliseconds!.Value, clock.GetLocalNow(), Label: CurrentAttemptLabel,
            DeviceProfileId: profile.Id, DeviceModel: profile.DisplayName);
        lastCapturedAttempt = completed;
        lastCapturedFirstSide = firstSide;
        history.Add(completed);
    }

    private DiagnosticMessage ApplyAbsoluteSideResult(SideResult result, TimingModeDefinition mode)
    {
        DiagnosticMessage label = DiagnosticMessage.F($"Terč {(result.Side == AttackSide.Left ? "L" : "P")}{result.Lane}");
        if (Phase != AttemptPhase.Running) return label + " (mimo měření)";
        if (mode.SelectLaneOnFirstResult)
        {
            if (ActiveLane is int lane && lane != result.Lane) return label + " (jiná dráha – ignorováno)";
            ActiveLane = result.Lane;
            firstSide ??= result.Side;
            int? previous = result.Side == AttackSide.Left ? LeftMilliseconds : RightMilliseconds;
            if (previous is int old)
            {
                if (old != result.Milliseconds) MarkDataError();
                return label;
            }
            if (result.Side == AttackSide.Left) LeftMilliseconds = result.Milliseconds;
            else RightMilliseconds = result.Milliseconds;
            if (LeftMilliseconds.HasValue && RightMilliseconds.HasValue) CompleteSingle(result.Lane);
        }
        else
        {
            var current = GetLaneMeasurement(result.Lane);
            int? previous = result.Side == AttackSide.Left ? current.LeftMilliseconds : current.RightMilliseconds;
            if (previous is int old)
            {
                if (old != result.Milliseconds) MarkDataError();
                return label;
            }
            laneMeasurements[result.Lane] = result.Side == AttackSide.Left
                ? current with { LeftMilliseconds = result.Milliseconds }
                : current with { RightMilliseconds = result.Milliseconds };
            if (laneMeasurements.Count == mode.RequiredResults && laneMeasurements.Values.All(l => l.ResultMilliseconds.HasValue))
                CompleteMulti();
        }
        return label;
    }

    private DiagnosticMessage ApplyRelayResult(RelayResult result)
    {
        DiagnosticMessage label = DiagnosticMessage.F($"Výsledný čas – dráha {result.Lane}");
        if (Phase != AttemptPhase.Running) return label + " (mimo měření)";
        var previous = GetLaneMeasurement(result.Lane);
        if (previous.RelayMilliseconds is int old)
        {
            if (old == result.Milliseconds) return label + " (opakovaná zpráva)";
            MarkDataError();
            return label + " (rozpor s výsledkem)";
        }
        laneMeasurements[result.Lane] = previous with { RelayMilliseconds = result.Milliseconds };
        if (laneMeasurements.Count == MeasurementMode?.RequiredResults) CompleteMulti();
        return label;
    }

    private DiagnosticMessage ApplyMultiAttackResult(AttackResult result)
    {
        DiagnosticMessage label = result.FirstSide switch
        {
            AttackSide.Left => DiagnosticMessage.F($"První terč L{result.Lane}"),
            AttackSide.Right => DiagnosticMessage.F($"První terč P{result.Lane}"),
            _ => DiagnosticMessage.F($"Výsledný čas – dráha {result.Lane}")
        };
        if (Phase != AttemptPhase.Running) return label + " (mimo měření)";
        var current = GetLaneMeasurement(result.Lane);
        if (result.FirstSide is AttackSide side)
        {
            if (laneFirstSides.TryGetValue(result.Lane, out var previous))
            {
                if (previous == side && (side == AttackSide.Left ? current.LeftMilliseconds : current.RightMilliseconds) == result.Milliseconds)
                    return label + " (opakovaná zpráva)";
                MarkDataError();
                return label + " (rozpor s prvním terčem)";
            }
            laneFirstSides[result.Lane] = side;
            laneMeasurements[result.Lane] = side == AttackSide.Left
                ? current with { LeftMilliseconds = result.Milliseconds }
                : current with { RightMilliseconds = result.Milliseconds };
            return label;
        }
        if (current.ResultMilliseconds is int completed)
        {
            if (completed == result.Milliseconds) return label + " (opakovaná zpráva)";
            MarkDataError();
            return label + " (rozpor s výsledkem)";
        }
        if (!laneFirstSides.TryGetValue(result.Lane, out var first) ||
            (first == AttackSide.Left ? current.LeftMilliseconds : current.RightMilliseconds) is not int firstTime ||
            result.Milliseconds < firstTime)
        {
            MarkDataError();
            return label + " (chybí nebo nesouhlasí první čas)";
        }
        laneMeasurements[result.Lane] = first == AttackSide.Left
            ? current with { RightMilliseconds = result.Milliseconds }
            : current with { LeftMilliseconds = result.Milliseconds };
        if (laneMeasurements.Count == MeasurementMode?.RequiredResults && laneMeasurements.Values.All(lane => lane.ResultMilliseconds.HasValue))
            CompleteMulti();
        return label;
    }

    private void CompleteMulti()
    {
        Phase = AttemptPhase.Complete;
        phaseStarted = null;
        var completed = new CompletedAttempt(AttemptNumber, 0, null, null, clock.GetLocalNow(),
            Configuration!.Value.Mode, LaneMeasurements.ToArray(), CurrentAttemptLabel, profile.Id, profile.DisplayName);
        lastCapturedAttempt = completed;
        history.Add(completed);
    }

    private void MarkDataError()
    {
        Phase = AttemptPhase.DataError;
        phaseStarted = null;
    }

    private void Log(ReadOnlySpan<byte> message, DiagnosticMessage description)
    {
        events.Add(new(clock.GetLocalNow(), description.Render(new UiText()), Convert.ToHexString(message), description));
        if (events.Count > 500) events.RemoveAt(0);
    }

    private void ClearAttempt()
    {
        AttemptNumber = attemptSequence;
        CurrentAttemptLabel = null;
        phaseStarted = null;
        preparationDurationSeconds = null;
        ActiveLane = null;
        laneMeasurements.Clear();
        laneFirstSides.Clear();
        firstSide = null;
        usesAbsoluteSides = null;
        LeftMilliseconds = null;
        RightMilliseconds = null;
    }
}


