// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Reflection;

namespace FireTime.Desktop;

internal static class ApplicationVersion
{
    internal static string Informational =>
        typeof(ApplicationVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(ApplicationVersion).Assembly.GetName().Version?.ToString() ?? L.T("Neznámá");

    internal static string Display => Informational.Split('+', 2)[0];
}
