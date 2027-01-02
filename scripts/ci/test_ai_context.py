from pathlib import Path
import re
import unittest

from scope import docs_only, mode

ROOT = Path(__file__).resolve().parents[2]


class AIContextTests(unittest.TestCase):
    def test_shared_policy(self):
        def policy(path):
            body = (ROOT / path).read_text(encoding="utf-8")
            self.assertEqual(body.count("<!-- BEGIN SHARED POLICY -->"), 1)
            self.assertEqual(body.count("<!-- END SHARED POLICY -->"), 1)
            return body.split("<!-- BEGIN SHARED POLICY -->", 1)[1].split(
                "<!-- END SHARED POLICY -->", 1)[0]
        self.assertEqual(policy("AGENTS.md"), policy(".github/copilot-instructions.md"))

    def test_context_and_relative_links(self):
        for name in ("AI-DEVELOPMENT-PROTOCOL.md", "DEVELOPMENT-CONTEXT.md", "HANDOFF.md", "ARCHITECTURE-DECISIONS.md"):
            path = ROOT / "docs" / name
            body = path.read_text(encoding="utf-8")
            for link in re.findall(r"\]\(([^)]+)\)", body):
                if link.startswith(("https://", "http://", "#")):
                    continue
                target = path.parent / link.split("#", 1)[0]
                self.assertTrue(target.is_file(), f"{path.name}: {link}")

    def test_client_metadata(self):
        for directory, suffix, names, required in (
            ("instructions", ".instructions.md", ("core", "persistence", "wisej", "winforms-nt", "testing"), "applyTo"),
            ("prompts", ".prompt.md", ("resume", "implement-phase", "verify-ci", "handoff"), "description"),
        ):
            for name in names:
                path = ROOT / ".github" / directory / (name + suffix)
                body = path.read_text(encoding="utf-8")
                self.assertTrue(body.startswith("---\n"), path)
                frontmatter = body.split("---\n", 2)[1]
                self.assertRegex(frontmatter, r'(?m)^description: "[^"]+"$')
                self.assertRegex(frontmatter, rf'(?m)^{required}: "[^"]+"$')

    def test_context_only_and_conservative_mixed_changes(self):
        paths = ["AGENTS.md", ".github/copilot-instructions.md",
                 ".github/instructions/core.instructions.md", ".github/prompts/resume.prompt.md",
                 "docs/HANDOFF.md", "README.md"]
        self.assertTrue(docs_only(paths))
        for event in ("pull_request", "push"):
            self.assertEqual(mode(event, paths), "docs")
        self.assertEqual(mode("workflow_dispatch", paths), "full")
        for path in (".github/workflows/ci.yml", ".github/instructions/a.yml",
                     ".github/prompts/x.prompt.md.sh", ".github/prompts/nested/x.prompt.md",
                     ".github/other.md", "scripts/ci/scope.py", "src/a.cs"):
            self.assertFalse(docs_only([*paths, path]))
            self.assertEqual(mode("pull_request", [*paths, path]), "full")


if __name__ == "__main__":
    unittest.main()
