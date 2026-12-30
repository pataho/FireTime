// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Core;

namespace FireTime.Desktop;

/// <summary>Language is selected at launch. Changing the saved preference never rebuilds an active session.</summary>
internal static class L
{
    internal static UiText Current { get; private set; } = new();
    internal static void Initialize(string language) => Current = new UiText(language);
    internal static string T(string source) => Current.Translate(source);
    internal static string F(FormattableString source) => Current.Format(source);
}
