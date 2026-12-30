// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Core;

/// <summary>Diagnostic template and arguments, independent of the selected UI language.</summary>
public sealed record DiagnosticMessage(string Source, FormattableString? Template = null, string? Suffix = null)
{
    public static implicit operator DiagnosticMessage(string source) => new(source);
    public static DiagnosticMessage F(FormattableString template) => new(template.Format, template);
    public static DiagnosticMessage operator +(DiagnosticMessage message, string suffix) => message with { Suffix = suffix };
    public string Render(UiText text) => (Template is null ? text.Translate(Source) : text.Format(Template)) +
        (Suffix is null ? "" : text.Translate(Suffix));
}
