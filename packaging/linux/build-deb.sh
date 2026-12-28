#!/usr/bin/env bash
# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
set -euo pipefail

if [[ $# != 3 ]]; then
    echo "Usage: $0 PUBLISH_DIR VERSION OUTPUT_DIR" >&2
    exit 2
fi
publish=$(realpath "$1")
version=$2
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[a-zA-Z0-9.]+)?$ ]] || { echo "Unsupported app version: $version" >&2; exit 2; }
# A pre-release must sort before the final release under Debian's version rules.
deb_version=${version/-/"~"}
mkdir -p "$3"
output=$(realpath "$3")
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
root=$(mktemp -d)
trap 'rm -rf -- "$root"' EXIT
chmod 755 "$root"

test -x "$publish/FireTime"
for notice in LICENSE NOTICE ADDITIONAL_TERMS.md TRADEMARKS.md THIRD_PARTY_NOTICES.md third-party/RESOLVED-PACKAGES.md; do
    test -s "$publish/$notice"
done
install -d "$root/DEBIAN" "$root/usr/lib/firetime" "$root/usr/bin" \
    "$root/usr/share/applications" "$root/usr/share/icons/hicolor/scalable/apps" \
    "$root/usr/share/doc/firetime"
cp -a "$publish/." "$root/usr/lib/firetime/"
install -m 755 "$here/firetime" "$root/usr/bin/firetime"
install -m 755 "$here/firetime-uninstall" "$root/usr/bin/firetime-uninstall"
install -m 644 "$here/firetime.desktop" "$root/usr/share/applications/firetime.desktop"
install -m 644 "$here/../../src/FireTime.Desktop/Assets/firetime.svg" \
    "$root/usr/share/icons/hicolor/scalable/apps/firetime.svg"

cat > "$root/usr/share/doc/firetime/copyright" <<'EOF'
FireTime original project material
Copyright © 2026 Patrik Horák
Original project: https://github.com/pataho/FireTime
License: GPL-3.0-only, with additional terms under section 7(b–e).

The full license and additional terms are installed at
/usr/lib/firetime/LICENSE and /usr/lib/firetime/ADDITIONAL_TERMS.md.
See also /usr/lib/firetime/NOTICE and /usr/lib/firetime/TRADEMARKS.md.
Bundled third-party components are subject to their own licenses; see
/usr/lib/firetime/THIRD_PARTY_NOTICES.md and /usr/lib/firetime/third-party/.
EOF

cat > "$root/DEBIAN/control" <<EOF
Package: firetime
Version: $deb_version
Architecture: amd64
Maintainer: FireTime <101118996+pataho@users.noreply.github.com>
Section: utils
Priority: optional
Depends: ca-certificates, libc6, libgcc-s1, libgssapi-krb5-2, libicu78 | libicu76 | libicu74 | libicu72 | libicu70, libssl3t64 | libssl3, libstdc++6, tzdata, zlib1g, libx11-6, libice6, libsm6, libfontconfig1, libxext6, libxi6, libxrandr2, libxcursor1, libxrender1, libxfixes3, libgl1
Homepage: https://github.com/pataho/FireTime
Description: Fire sport timing and virtual scoreboards
 Czech desktop companion to LV timing devices, with passive serial reception.
EOF
# No maintainer scripts touching user homes: use firetime-uninstall as the desktop user.
dpkg-deb --root-owner-group --build "$root" "$output/FireTime-${version}-linux-amd64.deb"
