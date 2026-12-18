# SPDX-License-Identifier: AGPL-3.0-only
# Copyright (c) 2026 CQMHV
import hashlib
import json
from pathlib import Path
import tarfile
import unittest
import zipfile


ROOT = Path(__file__).resolve().parents[2]
PACKAGE = "com.cqmhv.mobile-expression-converter"
REPOSITORY = "CQMHV/vrc-mobile-expression-converter"
PREVIEW = ROOT / "dist" / "preview"


def load(path):
    return json.loads(path.read_bytes())


class DistributionTests(unittest.TestCase):
    def test_package_identity_and_dependencies(self):
        manifest = load(ROOT / "Packages" / PACKAGE / "package.json")
        self.assertEqual(manifest["name"], PACKAGE)
        self.assertEqual(manifest["license"], "AGPL-3.0-only")
        self.assertIn("END OF TERMS AND CONDITIONS", (ROOT / "LICENSE").read_text(encoding="utf-8"))
        for dependency in ("com.vrchat.avatars", "nadena.dev.ndmf"):
            self.assertTrue(manifest["vpmDependencies"][dependency])

    def test_update_and_dependency_sources(self):
        source = load(ROOT / "source.json")
        self.assertEqual(source["id"], PACKAGE + ".repository")
        self.assertEqual(source["url"], "https://cqmhv.github.io/vrc-mobile-expression-converter/index.json")
        self.assertIn({"repo": REPOSITORY, "packages": [PACKAGE]}, source["githubRepos"])
        self.assertIn({"url": "https://vpm.nadena.dev/vpm.json", "packages": ["nadena.dev.ndmf"]},
                      source["vpmRepos"])

    def test_release_assets(self):
        manifest = load(PREVIEW / "package.json")
        version = manifest["version"]
        stem = f"{PACKAGE}-{version}"
        self.assertEqual(manifest["url"], f"https://github.com/{REPOSITORY}/releases/download/{version}/{stem}.zip")
        for line in (PREVIEW / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines():
            digest, name = line.split("  ")
            self.assertEqual(digest, hashlib.sha256((PREVIEW / name).read_bytes()).hexdigest())
        with zipfile.ZipFile(PREVIEW / f"{stem}.zip") as archive:
            self.assertEqual(json.loads(archive.read("package.json")), manifest)
            self.assertEqual(archive.read("LICENSE"), (ROOT / "LICENSE").read_bytes())
            self.assertIn("Runtime/MobileExpressionSettings.cs", archive.namelist())
            self.assertFalse(any(name.startswith((".git", "website/", "Assets/", "dist/"))
                                 for name in archive.namelist()))

    def test_manual_import_layout(self):
        manifest = load(PREVIEW / "package.json")
        root = "Assets/CQMHV/Mobile Expression Converter"
        guid = manifest["legacyFolders"][root]
        with tarfile.open(PREVIEW / f"{PACKAGE}-{manifest['version']}.unitypackage") as archive:
            paths = {archive.extractfile(item).read().decode(): item.name.split("/")[0]
                     for item in archive if item.name.endswith("/pathname")}
            self.assertEqual(paths[root], guid)
            self.assertIn(root + "/Editor/MobileExpressionPlugin.cs", paths)
            self.assertTrue(all(path == root or path.startswith(root + "/") for path in paths))
