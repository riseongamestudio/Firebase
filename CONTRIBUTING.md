# Contributing to Firebase

Authors and reviewers follow the [RiseOn revision 1 rules](https://github.com/riseongamestudio/upm/blob/422b91cb6ffd30371ef12b862f6ba5b99ddd7e7a/CONTRIBUTING.md). Launcher, lint, and release use the same immutable tooling SHA `aaf247b2f062e299945a67000425bd593d700074`; update SHA and digest only after reviewing the tooling diff.

Use Python 3.11+, run `python tools/riseon.py bootstrap`, and install requirements from the returned path. The launcher verifies SHA/digest; an exact UPM clone can be supplied with `--tooling-root <clone-upm>`. Verify bootstrap in a fresh copy without cache and confirm the pin is public before accepting CI.

```text
python tools/riseon.py check --all --worktree --repository riseongamestudio/Firebase
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Firebase
```

Record behavior and migration in `[Unreleased]`; check links, dependencies, C# BOM/CRLF/no final newline, and preserve existing GUIDs. Review Odin/no-Odin Editor/Android/iOS logs from a [fresh sandbox](https://github.com/riseongamestudio/upm/blob/422b91cb6ffd30371ef12b862f6ba5b99ddd7e7a/docs/sandbox.md); UI/native changes also need relevant images, interaction, build, or device evidence. Lint does not replace those checks.

Publishers follow the [release process](https://github.com/riseongamestudio/upm/blob/422b91cb6ffd30371ef12b862f6ba5b99ddd7e7a/docs/standards/release.md), commit code first, verify dependency closure, and dry-run before authorized remote actions. Lint reads the repository without secrets. Export-ignore excludes launcher, workflows, and tooling configuration from package archives.
