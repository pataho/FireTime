namespace FireTime.Core;

/// <summary>Explicit simulation source; shares timing logic but never live history.</summary>
public sealed class DemoSession(TimeProvider? clock = null) : TimingSession(true, clock) { }
