#!/usr/bin/env python3
# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
"""Collect legal files from the exact published NuGet dependency graph."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET

AVALONIA = {
    "avalonia", "avalonia.desktop", "avalonia.freedesktop",
    "avalonia.native", "avalonia.remote.protocol", "avalonia.skia",
    "avalonia.themes.fluent", "avalonia.win32", "avalonia.x11",
    "avalonia.harfbuzz", "avalonia.freedesktop.atspi",
}
SKIA = {"skiasharp", "skiasharp.nativeassets.linux", "skiasharp.nativeassets.win32",
        "skiasharp.nativeassets.macos", "skiasharp.nativeassets.webassembly"}
HARFBUZZ = {"harfbuzzsharp", "harfbuzzsharp.nativeassets.linux", "harfbuzzsharp.nativeassets.win32",
            "harfbuzzsharp.nativeassets.macos", "harfbuzzsharp.nativeassets.webassembly"}
PORTS = {"system.io.ports", "runtime.native.system.io.ports",
         "runtime.linux-x64.runtime.native.system.io.ports"}
RUNTIME = {"microsoft.netcore.app.runtime.linux-x64",
           "microsoft.netcore.app.runtime.win-x64"}
REVIEWED = {
    **{(name, "12.2.2"): "avalonia-12.2.2" for name in AVALONIA},
    **{(name, "3.119.4"): "skia-harfbuzz-3.119.4" for name in SKIA},
    **{(name, "8.3.1.3"): "skia-harfbuzz-3.119.4" for name in HARFBUZZ},
    **{(name, "11.0.1"): "dotnet-11.0.1" for name in PORTS},
    **{(name, "10.0.16"): "dotnet-10.0.16" for name in RUNTIME},
    ("avalonia.angle.windows.natives", "2.1.27548.20260419"): "angle",
    ("microcom.runtime", "0.11.7"): "microcom",
    ("tmds.dbus.protocol", "0.94.1"): "tmds-dbus-0.94.1",
}
LEGAL = re.compile(r"^(?:licen[cs]e|copying|copyright|notice|third[-_. ]?party|external[-_. ]dependency[-_. ]info|attribution)", re.I)
TEXT_EXTENSIONS = {"", ".txt", ".md", ".rst", ".html", ".htm"}
SAFE_PART = re.compile(r"^[A-Za-z0-9._+-]+$")


def is_legal_file(path):
    return path.is_file() and LEGAL.match(path.name) and path.suffix.lower() in TEXT_EXTENSIONS


def nuspec_license(package):
    specs = list(package.glob("*.nuspec"))
    if len(specs) != 1:
        raise ValueError(f"Expected one nuspec in {package}")
    root = ET.parse(specs[0]).getroot()
    license_node = root.find(".//{*}metadata/{*}license")
    if license_node is None:
        return "", "", specs[0]
    return license_node.get("type", ""), (license_node.text or "").strip(), specs[0]


def package_folder(package_folders, name, version):
    for folder in package_folders:
        path = folder / name.lower() / version.lower()
        if path.is_dir():
            return path
    raise ValueError(f"Restored package not found: {name}/{version}")


def collect(publish, assets, deps_file=None):
    third = publish / "third-party"
    if not (publish / "THIRD_PARTY_NOTICES.md").is_file() or not third.is_dir():
        raise ValueError("Publish output is missing the upstream third-party notice files")
    deps = json.loads((deps_file or publish / "FireTime.deps.json").read_text(encoding="utf-8-sig"))
    resolved = json.loads(assets.read_text(encoding="utf-8-sig"))
    folders = [Path(p) for p in resolved.get("packageFolders", {})]
    if os.environ.get("NUGET_PACKAGES"):
        folders.append(Path(os.environ["NUGET_PACKAGES"]))
    folders.append(Path.home() / ".nuget" / "packages")
    package_output = third / "packages"
    if package_output.exists():
        shutil.rmtree(package_output)
    entries = []
    for key, library in sorted(deps["libraries"].items(), key=lambda item: item[0].lower()):
        kind = library["type"]
        if kind == "project":
            continue
        if kind not in {"package", "runtimepack"}:
            raise ValueError(f"Unreviewed dependency kind: {key}: {kind}")
        name, version = key.rsplit("/", 1)
        if kind == "runtimepack" and name.lower().startswith("runtimepack."):
            name = name[len("runtimepack."):]
        if not SAFE_PART.fullmatch(name) or not SAFE_PART.fullmatch(version):
            raise ValueError(f"Invalid dependency identity: {key}")
        normalized = name.lower()
        group = REVIEWED.get((normalized, version))
        # The SDK selects the runtime servicing patch. A new patch is allowed
        # only when its matching package supplies its own legal documents.
        runtime_patch = normalized in RUNTIME and re.fullmatch(r"10\.0\.\d+", version)
        if group is None and not runtime_patch:
            raise ValueError(f"Unreviewed dependency: {name}/{version}; update the audit before release")
        package = package_folder(folders, name, version)
        license_type, license_value, spec = nuspec_license(package)
        expected = "BSD-3-Clause" if group == "angle" else "MIT"
        if license_type == "expression" and license_value != expected:
            raise ValueError(f"Unexpected license expression for {key}: {license_value}")
        if license_type not in {"", "expression", "file"}:
            raise ValueError(f"Unreviewed license metadata for {key}: {license_type}")
        legal_files = {p for p in package.rglob("*") if is_legal_file(p)}
        if license_type == "file":
            if not license_value:
                raise ValueError(f"Empty package license path for {key}")
            license_path = (package / license_value.replace("\\", "/")).resolve()
            if not license_path.is_relative_to(package.resolve()) or not license_path.is_file():
                raise ValueError(f"Invalid or missing packaged license for {key}")
            legal_files.add(license_path)
        destination = package_output / normalized / version
        destination.mkdir(parents=True, exist_ok=True)
        # Preserve original documentation bytes and the package's metadata.
        shutil.copyfile(spec, destination / spec.name)
        copied = []
        for source in sorted(legal_files, key=lambda p: p.as_posix().lower()):
            relative = source.resolve().relative_to(package.resolve())
            target = destination / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, target)
            copied.append(relative.as_posix())
        if group is not None:
            upstream = third / group
            if not upstream.is_dir() or not any(p.is_file() for p in upstream.iterdir()):
                raise ValueError(f"Missing reviewed upstream notices: {group}")
        elif not (any(re.match(r"^licen[cs]e", Path(p).name, re.I) for p in copied)
                  and any(re.match(r"^third[-_. ]?party", Path(p).name, re.I) for p in copied)):
            raise ValueError(f"New .NET runtime patch {version} lacks matching package license/notices")
        entries.append((name, version, expected, group, copied))
        print(f"{name}/{version}: {len(copied)} package legal file(s), upstream group: {group or 'package only'}")
    if not entries:
        raise ValueError("No distributed packages were found")
    lines = [
        "# Resolved third-party dependencies", "",
        "Generated from the published FireTime.deps.json, not just direct references.",
        "Original package metadata and legal documents are stored under packages/.",
        "The declared package license is not an exhaustive list of embedded native component licenses.",
        "",
        "| Package | Version | Declared package license | Reviewed upstream documents | Package legal files |",
        "| --- | --- | --- | --- | --- |",
    ]
    for name, version, license_name, group, copied in entries:
        path = f"packages/{name.lower()}/{version}"
        upstream = f"[{group}]({group}/)" if group else "Matching runtime package"
        lines.append(f"| {name} | {version} | {license_name} | {upstream} | [{len(copied)}]({path}/) |")
    (third / "RESOLVED-PACKAGES.md").write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--publish-dir", required=True, type=Path)
    parser.add_argument("--assets-file", default=Path("src/FireTime.Desktop/obj/project.assets.json"), type=Path)
    parser.add_argument("--deps-file", type=Path, help="Exact SDK bundle dependency manifest, captured before bundling")
    args = parser.parse_args()
    collect(args.publish_dir.resolve(), args.assets_file.resolve(), args.deps_file.resolve() if args.deps_file else None)
