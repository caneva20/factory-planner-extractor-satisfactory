# Agent Instructions

## Changelog

- `CHANGELOG.md` follows [Keep a Changelog](https://keepachangelog.com/). Version headings are `## [<version>] - <date>`, the open section is `## [Unreleased]`, and each version has a compare link at the bottom of the file.
- When a user-visible feature, change, or fix is finished, add one line to `[Unreleased]` under `Added`, `Changed`, `Deprecated`, `Removed`, `Fixed`, or `Security`. Add it in the same change, before reporting the work done.
- Write entries for the user of the exported data, not the code. Skip refactors, tests, and docs.
- The version follows [Semantic Versioning](https://semver.org/). Pick the bump from the highest-impact entry: a breaking change is major, `Added` or a user-visible `Changed` is minor, and fixes only are patch. While the version is below 1.0.0, a breaking change bumps minor.
- Release notes come from the changelog section for the tag, so keep `[Unreleased]` accurate. At release time, rename it to `[<version>] - <date>`, add a fresh empty `[Unreleased]` above it, and update the compare links.
