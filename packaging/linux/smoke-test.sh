#!/usr/bin/env bash
# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
# Called inside a disposable Debian or Ubuntu container, not on a developer workstation.
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
cat /etc/os-release
# Ensure this is the same universal package on every supported distribution.
test "$(dpkg --print-architecture)" = amd64
apt-get update -qq
apt-get install -y /previous/FireTime-0.2.0-alpha.6-linux-amd64.deb
previous_version=$(dpkg-query -W -f='${Version}' firetime)
useradd -m firetime-test
home=/home/firetime-test
config=$home/custom-config
prefs=$config/FireTime
runuser -u firetime-test -- mkdir -p "$prefs"
runuser -u firetime-test -- sh -c 'printf "%s\n" "{\"PreferredPort\":\"COM10\",\"Language\":\"en\"}" > "$1/settings.json"; printf "%s\n" "{\"SchemaVersion\":3,\"Active\":{\"Id\":\"71641202-37a0-4a14-8f25-d22f5be676ec\",\"Name\":\"Upgrade test\",\"Kind\":0,\"StartedAt\":\"2026-12-30T00:00:00Z\",\"Attempts\":[]},\"Archived\":[]}" > "$1/results.json"; touch "$1/settings.json.0123456789abcdef0123456789abcdef.tmp"; touch "$2/results.csv"' sh "$prefs" "$home"
settings_hash=$(sha256sum "$prefs/settings.json")
results_hash=$(sha256sum "$prefs/results.json")
apt-get install -y /packages/FireTime-*-linux-amd64.deb
dpkg --compare-versions "$(dpkg-query -W -f='${Version}' firetime)" gt "$previous_version"
printf "%s\n%s\n" "$settings_hash" "$results_hash" | sha256sum -c -
test -x /usr/lib/firetime/FireTime
for notice in LICENSE NOTICE ADDITIONAL_TERMS.md TRADEMARKS.md THIRD_PARTY_NOTICES.md third-party/RESOLVED-PACKAGES.md third-party/skia-harfbuzz/External-Dependency-Info.txt; do
    test -s "/usr/lib/firetime/$notice"
done
test -s /usr/share/doc/firetime/copyright
test -f /usr/share/applications/firetime.desktop
test -f /usr/share/icons/hicolor/scalable/apps/firetime.svg
apt-get install -y --reinstall /packages/FireTime-*-linux-amd64.deb
printf "%s\n%s\n" "$settings_hash" "$results_hash" | sha256sum -c -
runuser -u firetime-test -- env XDG_CONFIG_HOME="$config" firetime --purge-settings
test ! -e "$prefs/settings.json"
test ! -e "$prefs/settings.json.0123456789abcdef0123456789abcdef.tmp"
printf "%s\n" "$results_hash" | sha256sum -c -
test -f "$home/results.csv"
runuser -u firetime-test -- env XDG_CONFIG_HOME="$config" firetime --purge-settings
# Also exercise default config resolution with no XDG override.
runuser -u firetime-test -- mkdir -p "$home/.config/FireTime"
runuser -u firetime-test -- touch "$home/.config/FireTime/settings.json"
runuser -u firetime-test -- env -u XDG_CONFIG_HOME firetime --purge-settings
test ! -e "$home/.config/FireTime"
apt-get purge -y firetime
test ! -e /usr/lib/firetime
test ! -e /usr/share/doc/firetime
test ! -e /usr/bin/firetime
test ! -e /usr/bin/firetime-uninstall
printf "%s\n" "$results_hash" | sha256sum -c -
test ! -e /usr/share/applications/firetime.desktop
test ! -e /usr/share/icons/hicolor/scalable/apps/firetime.svg
test -f "$home/results.csv"
# Verify the candidate also installs cleanly after package removal, without touching user data.
apt-get install -y /packages/FireTime-*-linux-amd64.deb
test -x /usr/lib/firetime/FireTime
printf "%s\n" "$results_hash" | sha256sum -c -
apt-get purge -y firetime
test ! -e /usr/lib/firetime
printf "%s\n" "$results_hash" | sha256sum -c -
