import contextlib
import io
from pathlib import Path
import re
import subprocess
import tempfile
import unittest

from gate import DOCS, MAIN, FULL, validate
from scope import changed_paths, docs_only, mode

ROOT = Path(__file__).resolve().parents[2]
WORKFLOWS = ROOT / ".github/workflows"


class ScopeTests(unittest.TestCase):
    def test_docs_only(self):
        for p in (["README.md"], ["docs/foo.md", "docs/manual/chapter.md"]):
            self.assertTrue(docs_only(p))
            self.assertEqual(mode("pull_request", p), "docs")
            self.assertEqual(mode("push", p), "docs")
            self.assertEqual(mode("workflow_dispatch", p), "full")

    def test_conservative(self):
        for p in ([], ["src/code.cs"], ["docs/fixture.sql"], ["README.md", ".github/actions/test/action.yml"],
                  ["scripts/build-manual.py"], ["unknown"], ["Directory.Packages.props"], None):
            self.assertEqual(mode("pull_request", p), "full")
        self.assertEqual(mode("push", None), "full")
        self.assertEqual(mode("push", ["src/core.cs"]), "main")

    def test_real_git_diff(self):
        with tempfile.TemporaryDirectory() as path:
            def git(*args):
                return subprocess.check_output(["git", "-C", path, *args], text=True).strip()
            git("init", "-q")
            git("config", "user.name", "CI Test")
            git("config", "user.email", "ci@example.invalid")
            (Path(path) / "README.md").write_text("baseline")
            git("add", ".")
            git("commit", "-qm", "base")
            base = git("rev-parse", "HEAD")
            (Path(path) / "README.md").rename(Path(path) / "a.cs")
            git("add", "-A")
            git("commit", "-qm", "rename")
            head = git("rev-parse", "HEAD")
            import os
            previous = os.getcwd()
            try:
                os.chdir(path)
                self.assertEqual(set(changed_paths(base, head, pull_request=True)), {"README.md", "a.cs"})
                self.assertIsNone(changed_paths("0" * 40, head, pull_request=True))
            finally:
                os.chdir(previous)


class GateTests(unittest.TestCase):
    def results(self, mode, required):
        return {"scope": {"result": "success", "outputs": {"mode": mode}},
                **{name: {"result": "success" if name in required else "skipped"} for name in FULL}}

    def test_success_and_expected_skip(self):
        with contextlib.redirect_stdout(io.StringIO()):
            for name, required in (("full", FULL), ("main", MAIN), ("docs", DOCS)):
                validate(self.results(name, required))

    def test_failure_and_missing_suite(self):
        with contextlib.redirect_stdout(io.StringIO()):
            for outcome in ("failure", "cancelled", "skipped"):
                results = self.results("full", FULL)
                results["live_databases"]["result"] = outcome
                with self.assertRaises(ValueError):
                    validate(results)
            results = self.results("full", FULL)
            del results["ci"]
            with self.assertRaises(ValueError):
                validate(results)
            results = self.results("docs", DOCS)
            results["scope"]["result"] = "failure"
            with self.assertRaises(ValueError):
                validate(results)


class WorkflowInventoryTests(unittest.TestCase):
    def test_all_fourteen_suites_once(self):
        s = (WORKFLOWS / "full-regression.yml").read_text()
        called = re.findall(r"^  (\w+):\n    needs: scope\n(?:    if: [^\n]+\n)?    uses: \./\.github/workflows/([^\n]+)$", s, re.M)
        self.assertEqual(len(called), 14)
        self.assertEqual({name for name, _ in called}, FULL)
        for name, file in called:
            body = (WORKFLOWS / file).read_text()
            self.assertIn("  workflow_call:", body)
            self.assertIn("  workflow_dispatch:", body)
            self.assertNotRegex(body, r"(?m)^  (pull_request|push):")
            if name in DOCS:
                self.assertNotRegex(s, rf"(?m)^  {name}:\n    needs: scope\n    if:")
            else:
                self.assertIn(f"  {name}:\n    needs: scope\n    if:", s)
        self.assertNotIn("f18-winformsnt-video.yml", s)

    def test_platform_and_orm_cases(self):
        desktop = (WORKFLOWS / "passerodemo-winformsnt.yml").read_text()
        browser = (WORKFLOWS / "passerodemo-wisej.yml").read_text()
        self.assertIn("os: [ubuntu-latest, windows-latest, macos-latest]", desktop)
        self.assertIn("os: [ubuntu-24.04, windows-latest]", browser)
        for orm in ("Dapper", "EF", "Hybrid"):
            for reader in ("0", "1"):
                self.assertEqual(desktop.count(f"name: Run {orm} reader={reader}"), 1)
                self.assertEqual(browser.count(f"name: Exercise {orm} reader={reader}"), 1)
        demo = (WORKFLOWS / "passerodemo-live-schema.yml").read_text()
        self.assertIn("db: [postgresql, mysql, sqlserver, oracle]", demo)
        for orm in ("Dapper", "EntityFrameworkCore", "Hybrid"):
            self.assertEqual(demo.count(f"name: Fresh schema and CRUD ({orm})"), 1)
        live = (WORKFLOWS / "live-databases.yml").read_text()
        self.assertIn("db: [SqlServer, Oracle, MySql, PostgreSql]", live)
        self.assertIn("--live-only", live)
        for filename in ("f18-winformsnt-runtime.yml", "wisej-runtime.yml", "f19-pubs-wisej.yml", "f19-pubs-report.yml"):
            text = (WORKFLOWS / filename).read_text()
            for orm in ("Dapper", "EF"):
                self.assertIn(f"({orm})", text)
        for filename in ("live-databases.yml", "passerodemo-live-schema.yml"):
            text = (WORKFLOWS / filename).read_text()
            self.assertIn("actions/upload-artifact@v4", text)
            self.assertIn("actions/download-artifact@v4", text)
            self.assertIn("ci-source-sha.txt", text)
        core = (WORKFLOWS / "ci.yml").read_text()
        self.assertEqual(core.count("--reflection-accessors"), 3)
        self.assertEqual(core.count("dotnet build PasseroFramework-NT.slnx"), 3)
        self.assertIn("aot: ['false']", (WORKFLOWS / "f21-2-deployment.yml").read_text())


if __name__ == "__main__":
    unittest.main()
