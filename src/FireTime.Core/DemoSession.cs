// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Core;

/// <summary>Explicit simulation source; shares timing logic but never live history.</summary>
public sealed class DemoSession(TimeProvider? clock = null) : TimingSession(true, clock) { }
