#!/usr/bin/env python3
"""Offline tests for the one-off maintenance safety gates."""
import io
import json
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import patch
import zipfile

import maintain


class MaintenanceTests(unittest.TestCase):
    def test_manifests_and_deterministic_zip(self):
        manifest = {"libraries": {"Example/1.0": {"type": "package"}}}
        data = json.dumps(manifest).encode()
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            portable_zip = root / "portable.zip"
            with zipfile.ZipFile(portable_zip, "w") as archive:
                archive.writestr("FireTime.deps.json", data)
                archive.writestr("FireTime.exe", b"never execute")
            self.assertEqual(maintain.read_manifest(portable_zip), manifest)
            portable_tar = root / "portable.tar.gz"
            with tarfile.open(portable_tar, "w:gz") as archive:
                info = tarfile.TarInfo("./FireTime.deps.json")
                info.size = len(data)
                archive.addfile(info, io.BytesIO(data))
            self.assertEqual(maintain.read_manifest(portable_tar), manifest)
            with zipfile.ZipFile(portable_zip, "a") as archive:
                archive.writestr("other/FireTime.deps.json", data)
            with self.assertRaises(ValueError):
                maintain.read_manifest(portable_zip)
            source = root / "source"
            source.mkdir()
            (source / "LICENSE").write_text("test data")
            maintain.zip_tree(source, root / "1.zip")
            maintain.zip_tree(source, root / "2.zip")
            self.assertEqual(maintain.sha(root / "1.zip"), maintain.sha(root / "2.zip"))

    def test_release_verification_refuses_tag_or_asset_change(self):
        tag = "v0.1.0"
        expected = maintain.PLAN["releases"][tag]
        ref = {"object": {"type": "commit", "sha": expected["commit"]}}
        release = {"draft": False, "prerelease": True,
                   "assets": [{"name": n, "digest": h} for n, h in expected["assets"].items()]}
        with patch.object(maintain, "api", side_effect=[ref, release]):
            self.assertEqual(maintain.verify_release(tag), release)
        with patch.object(maintain, "api", return_value={"object": {"type": "commit", "sha": "changed"}}):
            with self.assertRaises(ValueError):
                maintain.verify_release(tag)
        release["assets"][0]["digest"] = "changed"
        with patch.object(maintain, "api", side_effect=[ref, release]):
            with self.assertRaises(ValueError):
                maintain.verify_release(tag)

    def test_cleanup_scope_and_changed_branch(self):
        config = maintain.PLAN["cleanup"]
        name, expected = next(iter(config["branches"].items()))
        branch = {"name": name, "commit": {"sha": expected["sha"]}, "protected": False}
        pr = {"merged_at": "verified", "head": {"sha": expected["sha"]}, "base": {"ref": "main"}}
        candidate = {"id": config["artifact_ids"][0], "name": config["artifact_names"][0],
                     "created_at": config["artifact_cutoff"], "workflow_run": {"id": -1}}
        newer = {"id": -100, "name": candidate["name"], "created_at": "9999-12-31T00:00:00Z",
                 "workflow_run": {"id": -2}}
        with patch.object(maintain, "pages", side_effect=[[[branch]], [{"artifacts": [candidate, newer]}]]), \
                patch.object(maintain, "api", return_value=pr):
            self.assertEqual(maintain.cleanup_plan(), ([name], [candidate["id"]]))
        branch["commit"]["sha"] = "changed"
        with patch.object(maintain, "pages", return_value=[[branch]]), patch.object(maintain, "api", return_value=pr):
            with self.assertRaises(ValueError):
                maintain.cleanup_plan()
        candidate["workflow_run"]["id"] = config["keep_run_ids"][0]
        with patch.object(maintain, "pages", side_effect=[[[]], [{"artifacts": [candidate]}]]):
            with self.assertRaises(ValueError):
                maintain.cleanup_plan()


if __name__ == "__main__":
    unittest.main()
