import tempfile
import unittest
from pathlib import Path

from publish_manual import publish


class PublishManualTests(unittest.TestCase):
    sha = "a" * 40
    repository = "owner/repository"
    stem = "PasseroFramework-NT_0.31.0_Developer_Manual"

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.docs = self.root / "docs"
        self.docs.mkdir()
        self.download = self.root / "download"
        self.artifact = self.download / "PasseroFramework-NT-0.31.0-Developer-Manual"
        self.artifact.mkdir(parents=True)
        (self.artifact / f"{self.stem}.md").write_text(
            f"# Document overview\n[Source](https://github.com/{self.repository}/blob/{self.sha}/LICENSE)\n",
            encoding="utf-8")
        (self.artifact / f"{self.stem}.pdf").write_bytes(b"%PDF-1.7\n")
        (self.artifact / f"{self.stem}.chm").write_bytes(b"ITSF\x00")

    def run_publish(self, run_id="123"):
        return publish(self.download, self.root, self.sha, run_id, self.repository)

    def test_exact_exports_and_provenance(self):
        self.assertTrue(self.run_publish())
        for source in self.artifact.iterdir():
            self.assertEqual(source.read_bytes(), (self.docs / source.name).read_bytes())
        manifest = (self.docs / "ManualSnapshot.md").read_text()
        self.assertIn(self.sha, manifest)
        self.assertIn("Actions run 123", manifest)
        self.assertIn("SHA-256", manifest)
        self.assertIn(f"{self.stem}.chm", manifest)

    def test_identical_artifact_does_not_update_manifest(self):
        self.run_publish()
        manifest = self.docs / "ManualSnapshot.md"
        before = manifest.read_bytes()
        self.assertFalse(self.run_publish("124"))
        self.assertEqual(before, manifest.read_bytes())

    def test_changed_artifact_updates_snapshot(self):
        self.run_publish()
        (self.artifact / f"{self.stem}.pdf").write_bytes(b"%PDF-1.7\nnew")
        self.assertTrue(self.run_publish("125"))
        self.assertIn("Actions run 125", (self.docs / "ManualSnapshot.md").read_text())

    def test_missing_export_leaves_existing_files(self):
        self.run_publish()
        before = {p.name: p.read_bytes() for p in self.docs.iterdir()}
        (self.artifact / f"{self.stem}.chm").unlink()
        with self.assertRaises(ValueError):
            self.run_publish()
        self.assertEqual(before, {p.name: p.read_bytes() for p in self.docs.iterdir()})

    def test_wrong_format_and_source_rejected(self):
        (self.artifact / f"{self.stem}.chm").write_bytes(b"not help")
        with self.assertRaises(ValueError):
            self.run_publish()
        self.assertEqual([], list(self.docs.iterdir()))
        (self.artifact / f"{self.stem}.chm").write_bytes(b"ITSF")
        with self.assertRaises(ValueError):
            publish(self.download, self.root, "b" * 40, "123", self.repository)
        self.assertEqual([], list(self.docs.iterdir()))

    def test_multiple_artifacts_or_extra_files_rejected(self):
        (self.download / "unexpected").mkdir()
        with self.assertRaises(ValueError):
            self.run_publish()
        (self.download / "unexpected").rmdir()
        (self.artifact / "unexpected.txt").write_text("extra")
        with self.assertRaises(ValueError):
            self.run_publish()
        self.assertEqual([], list(self.docs.iterdir()))


if __name__ == "__main__":
    unittest.main()
