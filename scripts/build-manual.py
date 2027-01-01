#!/usr/bin/env python3
"""Build a single source-based developer manual as Markdown, PDF and compiled HTML Help.
Dependencies: .NET 10 SDK (Roslyn API catalog), pandoc, Chrome/Chromium,
Free Pascal chmcmd and extract_chmLib. No database or UI project restore is required.
"""
import argparse
import html
from html.parser import HTMLParser
import os
from pathlib import Path
import posixpath
import re
import shutil
import subprocess
import tempfile
from urllib.parse import quote
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[1]
REPO = "https://github.com/gdelgiovine/PasseroFramework-NT"
CHAPTERS = [
    ("tutorial", "Practical MVVM guide from Model to View", "docs/manual/10-Practical-MVVM-Guide.md"),
    ("architecture", "Architecture and design principles", "docs/manual/01-Architecture.md"),
    ("quickstart", "Quickstart and examples", "docs/F21.3-Quickstart.md"),
    ("nuget", "NuGet distribution and migration", "docs/F21.3.2-NuGet-consolidation.md"),
    ("models", "Model definition and persistence", "docs/manual/02-Models-and-persistence.md"),
    ("execution-result", "Unified Execution Result", "docs/F21.3.4-Unified-Execution-Result.md"),
    ("editing", "Application development and transactions", "docs/manual/03-Editing-and-transactions.md"),
    ("queries", "Query construction, paging and QBE", "docs/manual/04-Queries-and-search.md"),
    ("qbe-results", "QBEForm Result Modes and Target Mapping", "docs/F21.3.5-QBE-Result-Modes.md"),
    ("session", "Sessions, dependency injection and authorization", "docs/manual/06-Sessions-and-security.md"),
    ("hybrid", "Hybrid ORM", "docs/F21.3.1-Hybrid-ORM.md"),
    ("serial-barcode-desktop-rad", "SerialBarcodeReader Desktop RAD", "docs/F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md"),
    ("residual-dev-parity", "Residual DEV utility, control and RAD parity", "docs/F21.4.8.7-Residual-DEV-Parity.md"),
    ("textbox-framed", "TextBoxFramed", "docs/F21.4.8.6-TextBoxFramed.md"),
    ("host-auth", "Host authentication and authorization", "docs/F21.4.8.5-Host-Authentication.md"),
    ("barcode-reader", "Barcode Reader and GS1", "docs/F21.4.8.1-Barcode-Reader.md"),
    ("reporting-ui-policy", "Reporting, UI security and responsive controls", "docs/F21.4.7-Reporting-Field-Policy-Responsive.md"),
    ("scaffolding", "Form scaffolding and code generation", "docs/F21.4.6-Scaffolding.md"),
    ("library-schema", "Library functions and DB schema tools", "docs/F21.4.5-Library-Schema-Tools.md"),
    ("navigator-rad", "Navigator, QBE and UI utilities", "docs/F21.4.4-Navigator-QBE-UI.md"),
    ("lookup", "DbLookUp controls", "docs/F21.4.3-DbLookup-Controls.md"),
    ("rad-binding", "RAD Binding and Model/DTO Mapping", "docs/F21.4.2-RAD-Binding-Model-DTO.md"),
    ("ui", "Presentation development with Wisej.NET and WinForms-NT", "docs/manual/05-UI-and-binding.md"),
    ("reporting", "QBEReport, report catalogs and output", "docs/manual/07-Reporting.md"),
    ("demo", "PasseroDemo application manual", "docs/manual/08-PasseroDemo.md"),
    ("operations", "Performance, observability and troubleshooting", "docs/manual/09-Operations.md"),
    ("migration", "Migration from PasseroFramework.Dev", "docs/F21.3-Migration.md"),
    ("deployment", "Deployment and compatibility", "docs/F21.2-Deployment.md"),
    ("api", "API contract reference", "docs/F21.3-API-reference.md"),
    ("ci", "CI/CD Optimization and Test Deduplication", "docs/F21.3.6-CI-Optimization.md"),
    ("roadmap", "Roadmap to 1.0", "docs/ROADMAP-1.0.md"),
]
STYLE = """
* { box-sizing: border-box; }
html { color: #17273a; background: white; }
body { font: 16px/1.53 Arial, 'DejaVu Sans', sans-serif; max-width: 1040px; margin: 0 auto; padding: 28px 34px 45px; }
h1, h2, h3, h4 { line-height: 1.23; color: #18395b; font-weight: 700; }
h1 { margin: 1.5em 0 .65em; border-bottom: 2px solid #287eaa; padding-bottom: .28em; }
h2 { margin: 1.35em 0 .5em; font-size: 1.35em; }
h3 { margin: 1.2em 0 .4em; font-size: 1.12em; }
h4 { font-size: 1.04em; }
header#title-block-header { border-top: 6px solid #287eaa; padding: 24px 0 18px; margin-bottom: 20px; }
header#title-block-header h1 { font-size: 2.45em; border: 0; margin: 8px 0; padding: 0; }
header#title-block-header p { color: #506377; margin: 4px 0; }
header#title-block-header .subtitle { font-size: 1.25em; font-weight: bold; color: #287eaa; }
p { margin: .55em 0 .8em; }
a { color: #17668d; text-decoration: underline; overflow-wrap: anywhere; }
ul, ol { padding-left: 1.5em; }
li { margin: .3em 0; }
table { border-collapse: collapse; width: 100%; margin: 1em 0; table-layout: auto; font-size: .88em; }
th, td { padding: .62em .7em; text-align: left; vertical-align: top; border: 1px solid #ccd8e2; overflow-wrap: anywhere; word-break: break-word; }
th { background: #e6eff6; color: #18395b; }
tbody tr:nth-child(even) { background: #f7fafc; }
code { font: .9em/1.45 'DejaVu Sans Mono', Consolas, monospace; overflow-wrap: anywhere; word-break: break-word; color: #15466b; background: #f0f5f8; padding: 0 .12em; }
pre { background: #f2f6fa; border: 1px solid #d5e0e9; border-left: 3px solid #287eaa; padding: .8em .9em; margin: .75em 0; white-space: pre-wrap; overflow-wrap: anywhere; word-break: break-word; }
pre code { background: none; padding: 0; color: inherit; white-space: pre-wrap; }
pre > code > span { white-space: pre-wrap !important; }
blockquote { border-left: 3px solid #7fa8c3; margin: .8em 0; padding-left: 1em; }
hr { border: none; border-top: 1px solid #ccd8e2; }
#TOC { background: #f5f8fa; border: 1px solid #ccd8e2; padding: 12px 20px; margin: 1em 0; }
@page {
  size: A4;
  margin: 16mm 16mm 17mm;
  @top-left { content: "PASSEROFRAMEWORK-NT  /  DEVELOPER MANUAL"; font: 8pt Arial; color: #61778c; }
  @bottom-left { content: "0.31.0  |  F21.4.8.8"; font: 8pt Arial; color: #61778c; }
  @bottom-right { content: counter(page) " / " counter(pages); font: 8pt Arial; color: #61778c; }
}
@media print {
  html, body { padding: 0; margin: 0; max-width: none; font-size: 10pt; line-height: 1.42; }
  body { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
  header#title-block-header { padding-top: 25mm; margin-bottom: 7mm; }
  h1:not(.title) { break-before: page; margin-top: 0; }
  h1#document-overview { break-before: avoid; }
  h1, h2, h3, h4 { break-after: avoid; }
  p, li { orphans: 3; widows: 3; }
  tr { break-inside: avoid; }
  thead { display: table-header-group; }
  table { table-layout: fixed; font-size: 9pt; }
  pre { font-size: 9pt; }
  a { text-decoration: none; }
}
"""

class Headings(HTMLParser):
    """Read pandoc-generated anchor IDs for the CHM contents and keyword index."""
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.items = []
        self.level = 0
        self.anchor = ""
        self.label = []
    def handle_starttag(self, tag, attrs):
        if tag in ("h2", "h3"):
            self.level = int(tag[1])
            self.anchor = dict(attrs).get("id", "")
            self.label = []
    def handle_data(self, data):
        if self.level:
            self.label.append(data)
    def handle_endtag(self, tag):
        if self.level and tag == f"h{self.level}":
            if self.anchor:
                self.items.append((self.level, self.anchor, "".join(self.label)))
            self.level = 0

def run(argv, **kwargs):
    print("+", " ".join(str(a) for a in argv), flush=True)
    subprocess.run([str(s) for s in argv], check=True, **kwargs)

def locate(*names):
    for name in names:
        found = shutil.which(name)
        if found:
            return found
    raise RuntimeError(f"Required program not found: {', '.join(names)}")

def rewrite_links(content, relative_file, ref, local=None):
    # The source files use relative links. Make the exported documents portable,
    # pinning all repository links to the source documentation commit.
    def replace(match):
        target = match.group(1)
        if target.startswith(("#", "http://", "https://", "mailto:")):
            return match.group(0)
        path, sep, fragment = target.partition("#")
        root_relative = posixpath.normpath(posixpath.join(posixpath.dirname(relative_file), path))
        if root_relative.startswith("../"):
            raise ValueError(f"Repository link escapes root: {target}")
        if not sep and local and root_relative in local:
            return "](" + local[root_relative] + ")"
        kind = "tree" if (ROOT / root_relative).is_dir() else "blob"
        url = f"{REPO}/{kind}/{ref}/{quote(root_relative, safe='/@:+,~')}"
        if sep:
            url += "#" + fragment
        return "](" + url + ")"
    # Fenced code blocks are examples, not Markdown links.
    pieces = re.split(r"(^\s*```[^\n]*\n.*?^\s*```\s*$)", content, flags=re.M | re.S)
    return "".join(piece if i % 2 else re.sub(r"\]\(([^()\s]+)\)", replace, piece)
                   for i, piece in enumerate(pieces))

def headings_slug(label):
    return re.sub(r"\s+", "-", re.sub(r"[^a-z0-9_\s-]", "", label.lower())).strip("-")

def render_html(pandoc, source, output, css, toc=False):
    args = [pandoc, str(source), "--from=gfm", "--to=html5",
            "--standalone", "--css", css, "--no-highlight", "--output", output]
    if toc:
        args += ["--toc", "--toc-depth=2"]
    run(args)

def sitemap_object(label, target):
    return ('<li><object type="text/sitemap"><param name="Name" value="' +
            html.escape(label, quote=True) + '"><param name="Local" value="' +
            html.escape(target, quote=True) + '"></object></li>')

def sitemap(items):
    return ('<!DOCTYPE HTML PUBLIC "-//IETF//DTD HTML//EN"><html><head>'
            '<meta charset="utf-8"></head><body><ul>\n' +
            "\n".join(items) + '\n</ul></body></html>\n')

def build_chm(pandoc, folder, chapters, overview, stem, output):
    chmcmd = locate("chmcmd", "chmcmd-3.2.2")
    extract = locate("extract_chmLib")
    (folder / "manual.css").write_text(STYLE, encoding="utf-8")
    index = "# Document overview\n\n" + overview
    for slug, title, _ in chapters:
        index = index.replace("#" + headings_slug(title) + ")", slug + ".html)")
    (folder / "index.md").write_text(index, encoding="utf-8")
    render_html(pandoc, folder / "index.md", folder / "index.html", "manual.css")
    files = ["index.html", "manual.css"]
    contents = [sitemap_object("Document overview", "index.html")]
    keywords = []
    for slug, title, content in chapters:
        md = folder / (slug + ".md")
        page = folder / (slug + ".html")
        md.write_text(content, encoding="utf-8")
        render_html(pandoc, md, page, "manual.css", toc=True)
        files.append(page.name)
        parser = Headings()
        parser.feed(page.read_text(encoding="utf-8"))
        # HTML Help supports a nested UL following the chapter's sitemap item.
        main = sitemap_object(title, page.name).removesuffix("</li>")
        children = [sitemap_object(label, page.name + "#" + anchor)
                    for level, anchor, label in parser.items if level == 2]
        contents.append(main + ("<ul>" + "\n".join(children) + "</ul>" if children else "") + "</li>")
        keywords.append((title, page.name))
        keywords.extend((label, page.name + "#" + anchor) for _, anchor, label in parser.items)
    (folder / "manual.hhc").write_text(sitemap(contents), encoding="utf-8")
    (folder / "manual.hhk").write_text(sitemap([sitemap_object(label, target)
        for label, target in sorted(keywords, key=lambda x: x[0].lower())]), encoding="utf-8")
    hhp = f"""[OPTIONS]
Compatibility=1.1 or later
Compiled file={stem}.chm
Contents file=manual.hhc
Index file=manual.hhk
Default topic=index.html
Title=PasseroFramework-NT 0.31.0 Developer Manual
Language=0x409 English (United States)
Full-text search=Yes
[FILES]
""" + "\n".join(files) + "\n"
    (folder / "manual.hhp").write_text(hhp, encoding="ascii")
    run([chmcmd, "manual.hhp"], cwd=folder)
    chm = folder / (stem + ".chm")
    if chm.read_bytes()[:4] != b"ITSF":
        raise RuntimeError("Invalid compiled HTML Help header")
    # Independently extract the archive and require every topic and stylesheet
    # to be present with the expected contents.
    unpacked = folder / "extracted"
    unpacked.mkdir()
    run([extract, chm, unpacked])
    for name in files:
        if (unpacked / name).read_bytes() != (folder / name).read_bytes():
            raise RuntimeError("CHM content mismatch: " + name)
    shutil.copyfile(chm, output)
    print("PASS CHM archive, topics and navigation", flush=True)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / "artifacts" / "manual")
    parser.add_argument("--source-ref", help="Immutable source revision for repository hyperlinks")
    parser.add_argument("--skip-chm", action="store_true", help="Local PDF/MD preview only; not used in release CI")
    args = parser.parse_args()
    version = ElementTree.parse(ROOT / "Directory.Build.props").findtext(".//Version")
    if version != "0.31.0":
        raise ValueError("Update the documentation baseline before exporting another version.")
    ref = args.source_ref or subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    if not re.fullmatch(r"[a-f0-9]{40}", ref):
        raise ValueError("Use the full, immutable Git commit SHA for source links.")
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    stem = f"PasseroFramework-NT_{version}_Developer_Manual"
    pandoc = locate("pandoc")
    chrome = locate("google-chrome", "google-chrome-stable", "chromium", "chromium-browser")
    chapters = []
    chm_chapters = []
    md_links = {relative: "#" + headings_slug(title) for _, title, relative in CHAPTERS}
    chm_links = {relative: slug + ".html" for slug, _, relative in CHAPTERS}
    for slug, title, relative in CHAPTERS:
        content = (ROOT / relative).read_text(encoding="utf-8")
        content = re.sub(r"\A# [^\n]+", "# " + title, content, count=1)
        chapters.append((slug, title, rewrite_links(content, relative, ref, md_links).strip() + "\n"))
        chm_chapters.append((slug, title, rewrite_links(content, relative, ref, chm_links).strip() + "\n"))
    with tempfile.TemporaryDirectory(prefix="passero-catalog-") as work:
        catalog_file = Path(work) / "catalog.md"
        run([locate("dotnet"), "run", "--project", ROOT / "tools/Passero.ApiCatalog",
             "--configuration", "Release", "--", ROOT, ref, catalog_file], cwd=ROOT)
        catalog = catalog_file.read_text(encoding="utf-8")
        entry = ("catalog", "Source API catalog", catalog)
        chapters.append(entry)
        chm_chapters.append(entry)
    prose_words = sum(len(c.split()) for _, _, c in chapters[:-1])
    if prose_words < 20000:
        raise RuntimeError(f"Manual prose coverage unexpectedly low: {prose_words} words")
    print(f"Manual word count (before generated declarations): {prose_words}; total including catalog: {sum(len(c.split()) for _, _, c in chapters)}", flush=True)
    overview = f"""**PasseroFramework-NT** is a modular .NET 10 / C# 14 MVVM framework for data-driven applications. This is a full developer reference and usage/architecture manual, including a practical MVVM tutorial: design and dependencies, model mapping, portable editing and transactions, queries, UI and designer conventions, security, reports, PasseroDemo, operations, migration, deployment and a source-generated declaration catalog.

- Baseline: **{version}**, phase **F21.4.7**.
- License: [MIT]({REPO}/blob/{ref}/LICENSE). Third-party licenses are separate.
- Architecture: portable Core and metadata, separate repository and DI assemblies, and two independent UI adapters. Three complete NuGet distributions bundle the same unmodified first-party DLLs and analyzer. Dapper and EF Core can share a session and one local Unit of Work through the included Hybrid assembly.
- Validated implementation snapshot: [25fd3ed]({REPO}/commit/25fd3ed949f6c848db43585f8ad38b7253bd30ac), 13/13 workflows and 85/85 executed jobs. Full WinForms-NT browser AOT is deferred; the LLVM bitcode issue is not resolved.
- Source documentation: [repository revision]({REPO}/tree/{ref}). The contract chapters explain behavioral semantics; the generated catalog provides source-declared public/protected signatures and XML summaries. Inherited/synthesized members and binary/external APIs are outside its scope; it is not a guarantee of visual designer or AOT parity.

## Contents

""" + "\n".join(f"- [{title}](#{headings_slug(title)})" for _, title, _ in chapters) + "\n"
    md = out / (stem + ".md")
    metadata = f"""---
title: "PasseroFramework-NT"
subtitle: "Architecture, application development and API reference | {version}"
date: "30 December 2026"
lang: en-US
---

# Document overview

"""
    md.write_text(metadata + overview + "\n" + "\n".join(c for _, _, c in chapters), encoding="utf-8")
    pdf = out / (stem + ".pdf")
    with tempfile.TemporaryDirectory(prefix="passero-manual-") as work:
        folder = Path(work)
        css = folder / "manual.css"
        css.write_text(STYLE, encoding="utf-8")
        htmlfile = folder / "manual.html"
        render_html(pandoc, md, htmlfile, "manual.css", toc=True)
        run([chrome, "--headless", "--no-sandbox", "--disable-dev-shm-usage", "--disable-gpu",
             "--no-pdf-header-footer", "--generate-pdf-document-outline",
             "--user-data-dir=" + str(folder / "chrome"), "--print-to-pdf=" + str(pdf),
             htmlfile.as_uri()])
        if pdf.read_bytes()[:4] != b"%PDF":
            raise RuntimeError("Invalid PDF output")
        if not args.skip_chm:
            chmdir = folder / "chm"
            chmdir.mkdir()
            build_chm(pandoc, chmdir, chm_chapters, overview, stem, out / (stem + ".chm"))
    print(f"PASS generated manual {version}: {out}", flush=True)

if __name__ == "__main__":
    main()
