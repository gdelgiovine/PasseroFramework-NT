"""Reject unexpected skips, incomplete scope and every non-successful required suite."""
import json
import os

DOCS = frozenset({"ci", "documentation"})
MAIN = DOCS | {"f19_pubs_report", "f19_pubs_wisej", "passerodemo_winformsnt",
               "passerodemo_wisej", "wisej_runtime"}
FULL = MAIN | {"aot_benchmarks", "f18_winformsnt_runtime", "f21_2_deployment",
               "live_databases", "packages", "passerodemo_live_schema", "wfnt_reportviewer"}


def validate(results):
    if set(results) != FULL | {"scope"}:
        raise ValueError("Missing or unexpected suites")
    scope = results["scope"]
    mode = scope.get("outputs", {}).get("mode")
    if scope["result"] != "success" or mode not in {"full", "main", "docs"}:
        raise ValueError("CI scope did not succeed")
    required = {"full": FULL, "main": MAIN, "docs": DOCS}[mode]
    errors = []
    for name, result in sorted(results.items()):
        expected = "success" if name in required or name == "scope" else "skipped"
        print(f"{name}: {result.get('result')} (expected {expected})")
        if result.get("result") != expected:
            errors.append(name)
    if errors:
        raise ValueError("Validation did not pass: " + ", ".join(errors))


if __name__ == "__main__":
    validate(json.loads(os.environ["SUITES"]))
