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
apt-get install -y /packages/FireTime-*-linux-amd64.deb
test -x /usr/lib/firetime/FireTime
for notice in LICENSE NOTICE ADDITIONAL_TERMS.md TRADEMARKS.md THIRD_PARTY_NOTICES.md third-party/RESOLVED-PACKAGES.md third-party/skia-harfbuzz/External-Dependency-Info.txt; do
    test -s "/usr/lib/firetime/$notice"
done
test -s /usr/share/doc/firetime/copyright
test -f /usr/share/applications/firetime.desktop
test -f /usr/share/icons/hicolor/scalable/apps/firetime.svg
useradd -m firetime-test
home=/home/firetime-test
config=$home/custom-config
prefs=$config/FireTime
runuser -u firetime-test -- mkdir -p "$prefs"
runuser -u firetime-test -- sh -c 'printf "%s\n" COM10 > "$1/settings.json"; touch "$1/settings.json.0123456789abcdef0123456789abcdef.tmp"; touch "$2/results.csv"' sh "$prefs" "$home"
apt-get install -y --reinstall /packages/FireTime-*-linux-amd64.deb
test "$(cat "$prefs/settings.json")" = COM10
runuser -u firetime-test -- env XDG_CONFIG_HOME="$config" firetime --purge-settings
test ! -e "$prefs"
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
test ! -e /usr/share/applications/firetime.desktop
test ! -e /usr/share/icons/hicolor/scalable/apps/firetime.svg
test -f "$home/results.csv"
