#!/usr/bin/env python3
# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
"""Explicitly scoped, one-off legacy release maintenance. Never replace release binaries."""
import argparse
import hashlib
import importlib.util
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import tarfile
import tempfile
import time
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[2]
PLAN = json.loads((Path(__file__).with_name("plan.json")).read_text())
REPO = PLAN["repository"]
NOTICE_FILES = ("LICENSE", "NOTICE", "ADDITIONAL_TERMS.md", "TRADEMARKS.md", "LEGACY_RELEASES.md")
MARKER = "<!-- firetime-legacy-license-v1 -->"


def gh(*args):
    return subprocess.check_output(["gh", *map(str, args)], text=True)


def api(path):
    return json.loads(gh("api", "repos/" + REPO + "/" + path))


def pages(path):
    return json.loads(gh("api", "--paginate", "--slurp", "repos/" + REPO + "/" + path))


def verify_release(tag):
    expected = PLAN["releases"][tag]
    ref = api("git/ref/tags/" + tag)["object"]
    if ref["type"] != "commit" or ref["sha"] != expected["commit"]:
        raise ValueError(f"{tag}: original tag has changed")
    release = api("releases/tags/" + tag)
    if release["draft"] or not release["prerelease"]:
        raise ValueError(f"{tag}: unexpected release state")
    assets = {x["name"]: x for x in release["assets"]}
    for name, digest in expected["assets"].items():
        if assets.get(name, {}).get("digest") != digest:
            raise ValueError(f"{tag}: original asset changed or missing: {name}")
    return release


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def read_manifest(path):
    """Read only the single published manifest; never extract or run binaries."""
    if path.suffix == ".zip":
        with zipfile.ZipFile(path) as archive:
            members = [x for x in archive.infolist()
                       if not x.is_dir() and PurePosixPath(x.filename).name == "FireTime.deps.json"]
            if len(members) != 1 or members[0].file_size > 4_000_000:
                raise ValueError(f"Unexpected manifest in {path.name}")
            data = archive.read(members[0])
    else:
        with tarfile.open(path, "r:gz") as archive:
            members = [x for x in archive.getmembers()
                       if x.isfile() and PurePosixPath(x.name).name == "FireTime.deps.json"]
            if len(members) != 1 or members[0].size > 4_000_000:
                raise ValueError(f"Unexpected manifest in {path.name}")
            with archive.extractfile(members[0]) as stream:
                data = stream.read()
    return json.loads(data)


def load_collector():
    spec = importlib.util.spec_from_file_location("collector", ROOT / "packaging/collect-third-party-notices.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def obtain_packages(manifest, cache, collector):
    """Retrieve the exact manifest versions from NuGet, never resolve latest versions."""
    for key, info in manifest["libraries"].items():
        if info["type"] == "project":
            continue
        name, version = key.rsplit("/", 1)
        if info["type"] == "runtimepack" and name.lower().startswith("runtimepack."):
            name = name[len("runtimepack."):]
        name, version = name.lower(), version.lower()
        if not collector.SAFE_PART.fullmatch(name) or not collector.SAFE_PART.fullmatch(version):
            raise ValueError(f"Invalid NuGet identity: {key}")
        group = collector.REVIEWED.get((name, version))
        if group is None and not (name in collector.RUNTIME and re.fullmatch(r"10\.0\.\d+", version)):
            raise ValueError(f"Unreviewed legacy package: {key}")
        folder = cache / name / version
        if folder.is_dir():
            continue
        url = f"https://api.nuget.org/v3-flatcontainer/{name}/{version}/{name}.{version}.nupkg"
        with tempfile.TemporaryDirectory(dir=cache) as tmp:
            package = Path(tmp) / "package.nupkg"
            with urllib.request.urlopen(url, timeout=120) as response, package.open("wb") as target:
                shutil.copyfileobj(response, target)
            unpack = Path(tmp) / "unpacked"
            unpack.mkdir()
            with zipfile.ZipFile(package) as archive:
                for member in archive.infolist():
                    parts = PurePosixPath(member.filename)
                    if parts.is_absolute() or ".." in parts.parts or "\\" in member.filename:
                        raise ValueError(f"Unsafe package member: {member.filename}")
                    if member.is_dir():
                        continue
                    target = unpack.joinpath(*parts.parts)
                    target.parent.mkdir(parents=True, exist_ok=True)
                    with archive.open(member) as source, target.open("wb") as out:
                        shutil.copyfileobj(source, out)
            # The existing collector validates package metadata and legal files.
            folder.parent.mkdir(parents=True, exist_ok=True)
            unpack.rename(folder)


def zip_tree(root, destination):
    """Stable bytes for a safely repeatable upload."""
    with zipfile.ZipFile(destination, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for path in sorted(root.rglob("*")):
            if path.is_file():
                info = zipfile.ZipInfo(path.relative_to(root).as_posix(), date_time=(1980, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                archive.writestr(info, path.read_bytes())


def bundle_names(tag):
    prefix = f"FireTime-{tag[1:]}-licenses"
    return prefix + ".zip", prefix + "-SHA256SUMS.txt"


def prepare(output):
    output.mkdir(parents=True, exist_ok=True)
    collector = load_collector()
    with tempfile.TemporaryDirectory() as working:
        base = Path(working)
        cache = base / "nuget"
        cache.mkdir()
        assets = base / "project.assets.json"
        assets.write_text(json.dumps({"packageFolders": {str(cache): {}}}))
        for tag, expected in PLAN["releases"].items():
            verify_release(tag)
            downloads = base / tag / "downloads"
            downloads.mkdir(parents=True)
            bundle = base / tag / "licenses"
            bundle.mkdir()
            for filename in NOTICE_FILES:
                shutil.copyfile(ROOT / filename, bundle / filename)
            shutil.copyfile(ROOT / "THIRD_PARTY_NOTICES.md", bundle / "THIRD_PARTY_NOTICES.md")
            shutil.copytree(ROOT / "third-party", bundle / "third-party")
            for platform, extension in (("windows-x64", "win-x64.zip"), ("linux-x64", "linux-x64.tar.gz")):
                name = f"FireTime-{tag[1:]}-{extension}"
                gh("release", "download", tag, "--repo", REPO, "--pattern", name, "--dir", downloads)
                binary = downloads / name
                if "sha256:" + sha(binary) != expected["assets"][name]:
                    raise ValueError(f"{name}: downloaded bytes do not match audited SHA256")
                manifest = read_manifest(binary)
                obtain_packages(manifest, cache, collector)
                platform_dir = bundle / platform
                platform_dir.mkdir()
                (platform_dir / "FireTime.deps.json").write_text(json.dumps(manifest, indent=2) + "\n")
                shutil.copyfile(ROOT / "THIRD_PARTY_NOTICES.md", platform_dir / "THIRD_PARTY_NOTICES.md")
                shutil.copytree(ROOT / "third-party", platform_dir / "third-party")
                collector.collect(platform_dir, assets)
            if expected["installer_compiler"]:
                installer = bundle / "windows-installer"
                installer.mkdir()
                shutil.copyfile(ROOT / "packaging/legacy-release-maintenance/innosetup-6.7.1-license.txt",
                                installer / "LICENSE.txt")
                (installer / "README.md").write_text(
                    "Inno Setup 6.7.1, confirmed by original Windows release build logs.\n"
                    "Source: https://github.com/jrsoftware/issrc/blob/is-6_7_1/license.txt\n"
                    "The installer used the same Windows publish directory as the portable archive.\n")
            (bundle / "README.md").write_text(
                f"# FireTime {tag} — supplementary license and notice documents\n\n"
                f"Original corresponding source: https://github.com/{REPO}/tree/{expected['commit']}\n\n"
                "Original FireTime material is covered by LICENSE and ADDITIONAL_TERMS.md; "
                "see NOTICE and LEGACY_RELEASES.md. Third-party components retain their licenses.\n\n"
                "Each platform directory contains the exact dependency inventory from its original "
                "portable release manifest, exact NuGet legal files, and reviewed upstream notices. "
                "The general notice index and upstream directory also include some reference material "
                "not present in every historical platform build. The generated RESOLVED-PACKAGES.md "
                "identifies the exact packages. The original release binaries and checksums are unchanged.\n")
            zip_name, hash_name = bundle_names(tag)
            destination = output / zip_name
            zip_tree(bundle, destination)
            (output / hash_name).write_text(f"{sha(destination)}  {zip_name}\n")
            print(f"Prepared {zip_name} and {hash_name}")
    cleanup_plan()


def publish(output):
    # Preflight every release and every generated bundle before the first write.
    for tag in PLAN["releases"]:
        verify_release(tag)
        name, check = bundle_names(tag)
        if (output / check).read_text().strip() != f"{sha(output / name)}  {name}":
            raise ValueError(f"{tag}: supplement checksum mismatch")
    for tag in PLAN["releases"]:
        name, check = bundle_names(tag)
        release = verify_release(tag)
        existing = {x["name"]: x for x in release["assets"]}
        for filename in (name, check):
            if filename in existing:
                if existing[filename].get("digest") != "sha256:" + sha(output / filename):
                    raise ValueError(f"{tag}: existing supplement differs; refusing replacement")
            else:
                gh("release", "upload", tag, output / filename, "--repo", REPO)
        release = verify_release(tag)
        uploaded = {x["name"]: x.get("digest") for x in release["assets"]}
        for filename in (name, check):
            if uploaded.get(filename) != "sha256:" + sha(output / filename):
                raise ValueError(f"{tag}: uploaded supplement verification failed")
        if MARKER not in (release["body"] or ""):
            supplement = (
                f"\n\n{MARKER}\n## License and third-party notices\n\n"
                "The copyright holder licenses the original FireTime material in this historical "
                "release under GPL-3.0-only and the additional section 7 terms in the attached "
                "license bundle. Third-party components retain their respective licenses.\n\n"
                f"Download **{name}** and its supplemental SHA256 checksums. "
                "Keep these legal documents with any redistribution. The original binaries, "
                "original SHA256SUMS.txt and release tag have not changed.\n")
            with tempfile.TemporaryDirectory() as tmp:
                notes = Path(tmp) / "notes.md"
                notes.write_text((release["body"] or "").rstrip() + supplement)
                gh("release", "edit", tag, "--repo", REPO, "--notes-file", notes)
        if MARKER not in (verify_release(tag)["body"] or ""):
            raise ValueError(f"{tag}: release note verification failed")
        print(f"Verified license supplementation: {tag}")


def cleanup_plan():
    config = PLAN["cleanup"]
    branches = {b["name"]: b for page in pages("branches?per_page=100") for b in page}
    branch_targets = []
    for name, expected in config["branches"].items():
        if name not in branches:
            continue
        pr = api(f"pulls/{expected['pr']}")
        if (branches[name]["commit"]["sha"] != expected["sha"] or branches[name]["protected"]
                or not pr["merged_at"] or pr["head"]["sha"] != expected["sha"]
                or pr["base"]["ref"] != "main"):
            raise ValueError(f"Branch changed, protected, or not confirmed merged: {name}")
        branch_targets.append(name)
    ids = set(config["artifact_ids"])
    artifacts = [a for page in pages("actions/artifacts?per_page=100") for a in page["artifacts"]]
    artifact_targets = []
    for item in artifacts:
        if item["id"] not in ids:
            continue
        run = item.get("workflow_run") or {}
        if (item["name"] not in config["artifact_names"] or item["created_at"] > config["artifact_cutoff"]
                or not run.get("id") or run["id"] in config["keep_run_ids"]):
            raise ValueError(f"Artifact no longer satisfies audit constraints: {item['id']}")
        artifact_targets.append(item["id"])
    print(f"Cleanup candidates: {len(branch_targets)} merged branches, {len(artifact_targets)} audited CI artifacts.")
    for name in branch_targets:
        print(f"  {name}")
    return branch_targets, artifact_targets


def cleanup():
    # The release supplements must exist and their notes must be present before any deletion.
    for tag in PLAN["releases"]:
        release = verify_release(tag)
        names = {a["name"] for a in release["assets"]}
        if not set(bundle_names(tag)).issubset(names) or MARKER not in (release["body"] or ""):
            raise ValueError(f"{tag}: license supplement not confirmed")
    branches, artifacts = cleanup_plan()
    for name in branches:
        # Re-read immediately before deleting; do not delete a newly advanced branch.
        if api("git/ref/heads/" + name)["object"]["sha"] != PLAN["cleanup"]["branches"][name]["sha"]:
            raise ValueError(f"Branch advanced: {name}")
        gh("api", "--method", "DELETE", f"repos/{REPO}/git/refs/heads/{name}")
    for artifact in artifacts:
        gh("api", "--method", "DELETE", f"repos/{REPO}/actions/artifacts/{artifact}")
        # Avoid a burst of hundreds of write requests against GitHub.
        time.sleep(1.05)
    remaining = cleanup_plan()
    if any(remaining):
        raise ValueError("Not all audited cleanup targets were removed")
    print("Cleanup completed; release assets, tags, main and release/0.1 preserved.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("prepare", "publish", "cleanup"))
    parser.add_argument("--output", type=Path, default=Path("legacy-license-bundles"))
    args = parser.parse_args()
    if os.environ.get("GITHUB_REPOSITORY") != REPO or os.environ.get("GITHUB_REF") != "refs/heads/main":
        raise SystemExit("Refusing to run outside the audited repository and main branch.")
    if args.operation == "prepare":
        prepare(args.output.resolve())
    elif args.operation == "publish":
        publish(args.output.resolve())
    else:
        cleanup()
