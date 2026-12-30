# Developer documentation and exports

The 0.31.0 manual consolidates the [Quickstart](F21.3-Quickstart.md), [API reference](F21.3-API-reference.md), [Hybrid ORM](F21.3.1-Hybrid-ORM.md), [Migration guide](F21.3-Migration.md), [Deployment audit](F21.2-Deployment.md) and [Roadmap](ROADMAP-1.0.md). These Markdown chapters are the source of truth. No separate hand-edited PDF or CHM is maintained.

Use the [Developer documentation workflow](../.github/workflows/documentation.yml) to build the files from the exact checked-out Git revision and download the artifact from the corresponding [Actions workflow](https://github.com/gdelgiovine/PasseroFramework-NT/actions/workflows/documentation.yml):

- `PasseroFramework-NT_0.31.0_Developer_Manual.md` — portable consolidated Markdown.
- `PasseroFramework-NT_0.31.0_Developer_Manual.pdf` — printable manual.
- `PasseroFramework-NT_0.31.0_Developer_Manual.chm` — compiled Windows HTML Help, with topic tree and keyword index.

Local generation (Ubuntu 24.04; Google Chrome or Chromium must be installed):

```sh
sudo apt-get update
sudo apt-get install -y pandoc fp-utils libchm-bin
python3 scripts/build-manual.py
```

The exporter rewrites relative source links to the exact Git revision. The HTML Help compiler creates a real ITSF archive, which is independently extracted and checked for all topics and the stylesheet. The CI job also verifies PDF text. The CHM can be opened locally in Windows HTML Help; Windows may require unblocking a downloaded CHM in file properties before opening it. `--skip-chm` is available only for local PDF/Markdown preview; CI requires all three outputs. The published artifact is a documentation snapshot, not a new package or framework release.
