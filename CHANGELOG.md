# Changelog

All notable changes to this package are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this package adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.5.3] - 2026-12-11

### Added
- Review Dashboard shows `Còn mở: N (chưa duyệt X | chờ sửa Y)` above the tab content and the open count in each tab label (`Risk Zones (n)`, ...). Open = not `Giữ` and not verified `Fixed`.
- Toggle `Ẩn mục đã Giữ (K)` (on by default) hides reviewed items; turn it off to see them dimmed with `Giữ` still selected.

### Fixed
- `Giữ` decisions are no longer dropped when a new report does not contain the item; they come back if a later report lists it again.

## [0.5.2] - 2026-12-11

### Fixed
- `Run PR Review` and `Verify Fixes` could not write their JSON: the CLI only matches file permission rules written as `Edit(path)`, not `Write(path)`. Both now allow `Edit(Temp/maris-pr-review-report.json)` and `Edit(Temp/maris-pr-review-verify.json)`, which cover the write tool for that single file.

## [0.5.1] - 2026-12-11

### Changed
- `Run Fix` removed: the dashboard never edits code. Fixing stays with the reviewer: `Copy Fix Prompt` and paste it into the agent of their choice.
- `Verify Fixes (N)` replaces it: runs `claude -p` read-only (`Read,Grep,Glob`, read-only `git`, and `Write` limited to `Temp/maris-pr-review-verify.json`) over only the items marked `Sửa`/`Đưa ra Inspector`, and writes one result per item. Cards show `Fixed`/`Partial`/`NotFixed` with the evidence; a summary and any `newIssues` caused by the fix appear in the run panel. Results older than the current report are ignored.

## [0.5.0] - 2026-12-11

### Added
- Review Dashboard toolbar: `Run PR Review` runs `claude -p` locally (after `Prepare Context`) with read-only tools plus `Write` limited to `Temp/maris-pr-review-report.json`; the dashboard refreshes when the report lands.
- `Run Fix (N)` runs `claude -p` with the Fix Prompt (non-interactive wording) restricted to `Read,Edit,Grep`, after a confirmation listing the files and warning when the working tree is dirty. It never commits; afterwards it shows `git diff --stat`, the log, and `Re-run PR Review`.
- Run panel with elapsed time, `Hủy` (kills the process tree) and log view; run state survives domain reload (`SessionState`, output redirected to `Temp/maris-claude-<kind>.log`). One-time consent dialog stored in `EditorPrefs`.

### Changed
- Triage keeps `Giữ` decisions (and notes) across new reports; other decisions reset. Keys no longer include the line number, so a kept item survives line shifts; entries absent from the new report are dropped.

## [0.4.3] - 2026-12-11

### Changed
- `Copy Fix Prompt` is richer: `Đưa ra Inspector` items carry the current value (as the field default), a naming/`[FormerlySerializedAs]` reminder and the prefabs/scenes from Blast Radius; `Sửa` items with no note tell the AI to ask instead of guessing; every item shows its `symbol`; the prompt ends with ask-when-ambiguous and report-back instructions.
- Report schema: optional `symbol` (`Class.Method`) on `riskTriage`, `provenance` and `assumptions`; `pr-review` skill writes it and requires `provenance.item` to be the literal value.

## [0.4.2] - 2026-12-11

### Added
- Review Dashboard triage: every card in Risk Zones, Numbers & Logic Provenance and Assumptions has a decision selector (`Chưa duyệt` / `Giữ` / `Sửa` / `Đưa ra Inspector`) and a one-line note; `Giữ` cards are dimmed.
- Triage state is saved to `Temp/maris-pr-review-triage.json`, bound to the timestamp of the current report, and survives domain reload and recompile.
- Toolbar button `Copy Fix Prompt (N)` copies a Markdown prompt of all `Sửa`/`Đưa ra Inspector` items grouped by `file:line` (issue type, requested action, reviewer note, project-rules reminder) to the clipboard and confirms in the window status bar.

## [0.4.1] - 2026-12-11

### Changed
- Version bump after verifying the Review Dashboard and the offline Mermaid renderer in the Unity Editor; no functional changes.

## [0.4.0] - 2026-12-11

### Added
- `BlastRadiusScanner`: maps each `.cs` changed in the PR to the `.prefab`/`.unity` files that attach it, by reading the script GUID from its `.meta` and scanning the YAML text of `Assets/` (no `AssetDatabase.LoadAllAssetsAtPath`).
- `Temp/maris-pr-review-context.md` has a `## Blast Radius (Affected Prefabs & Scenes)` section, produced by `BlastRadiusScanner` from the Unity menu and by an equivalent `grep` scan in `pr-check.sh` from the terminal.
- `pr-review` skill: five review pillars (Guided Walkthrough, Risk Triage, Numbers & Logic Provenance Audit, Implicit Assumption Audit, Blast Radius) written to `Temp/maris-pr-review-report.json`, with a short summary in chat. Every `AIInvented` value is also a `Red` risk.
- `Tools > Maris AI Guardrails > Review Dashboard`: reads the report and refreshes when it changes; behavioral delta, Mermaid text with Copy, reading order, Red/Yellow/Green risk filter, provenance table highlighting `AIInvented`, assumptions and affected prefabs/scenes. Items jump to the code line or ping/open the asset. `Prepare Context` button calls `PRReviewHelper.Prepare()`.

- Offline Mermaid renderer (`MermaidDiagramRenderer`, `MermaidParser`) draws `sequenceDiagram` (participants, `->>`/`-->>`/`->`/`-->`, `alt`/`else`/`end`, `Note over`) and `flowchart TD`/`LR` with `GUI`/`Handles`; no network calls. A participant named like a project `.cs` file opens that file. Overview toolbar: `Diagram / Raw Text`, `Copy Mermaid`, and `Render Local mmdc` (shown only when `mmdc` is on `PATH`; writes `Temp/maris-diagram.png`).

### Changed
- `PRReviewHelper` passes the scanner result to `pr-check.sh` through `MARIS_BLAST_RADIUS_FILE`; `pr-check.sh` falls back to its own scan when the variable is unset.
- Dashboard: scripts with no prefab/scene reference are grouped in a foldout; Reading Order pings `.unity`/`.prefab` entries instead of opening them in the IDE; a warning shows when an `AIInvented` provenance item has no matching `Red` risk.
- `pr-review` skill: Mermaid syntax constraints for the offline renderer; `provenance` is written before `riskTriage`, and only `AIInvented` items become `Red` risks.

## [0.3.0] - 2026-12-11

### Added
- Roslyn analyzer `Analyzers/Maris.AIGuardrails.Analyzers.dll` (source and unit tests in `AnalyzersSrc~/`), all rules at `Warning` severity:
  - `MARIS001`: file over 500 effective lines (blank lines and `using` block excluded, `*.g.cs` skipped).
  - `MARIS002`: `public` field in a class deriving from `MonoBehaviour` (`const` and `static readonly` ignored).
  - `MARIS003`: LINQ, string concatenation, `GetComponent*`, `FindObjectOfType*` or `Camera.main` inside `Update`/`FixedUpdate`/`LateUpdate`.
  - `MARIS004`: raw string passed to `Animator`/`Material` setters inside a frame loop.
  - `MARIS005`: `.tag ==`/`!=` instead of `CompareTag`.
  - `MARIS006`: `async void` methods.
  - `MARIS007`: `new WaitForSeconds` and other yield instructions inside loops.
  - `MARIS008`: empty Unity lifecycle methods (`virtual` ones ignored).
  - `MARIS009`: `Debug.Log`, `Debug.LogWarning`, `Debug.LogError` calls.
- Analyzer scope is limited to `Assets/Scripts`, `Assets/_Game/Scripts` and `Assets/Modules` (subfolders included).
- Pre-commit hook blocks new comments in added lines of `.cs` files; bypass with `guardrails-ignore` or `ALLOW_NEW_COMMENTS=1`.
- AI rules and PR review skill: event/async lifecycle symmetry with `destroyCancellationToken`, no hard-coded runtime lookups, `NonAlloc` APIs.

### Changed
- Maximum `.cs` file length raised from 250 to 500 lines.
- README documents the `MARIS001`-`MARIS009` table and how to enable the analyzer (`RoslynAnalyzer` asset label).

### Removed
- Regex anti-pattern scan (old Rule 4) from the pre-commit hook, replaced by the analyzer.

## [0.2.0] - 2026-12-11

### Added
- `AISync`: automatically copies `AI~/` rules and the PR review skill into the project's `.claude/` folder when the package changes, with `Sync AI Rules & Skills` and `Clean Synced AI Files` menu items.
- `PRReviewHelper` (`Prepare PR Review` menu) and `AI~/scripts/pr-check.sh` that collect review context into `Temp/maris-pr-review-context.md`.
- PR review workflow and expanded `pr-review` skill.

### Changed
- Hardened `GitHooksSetup` and `AssetReferenceValidator`.

## [0.1.0] - 2026-12-11

### Added
- Initial release of Maris AI Guardrails.
- Tier 1 pre-commit hook: `.cs`/`.meta` pairing, diff size limit, code mixed with scene/prefab changes, `ProjectSettings/` protection, C# anti-pattern scan.
- Tier 2 `AssetReferenceValidator` (Editor and batchmode) for `Missing Script` and broken references in Prefabs and Scenes.
- `GitHooksSetup` menu to install and uninstall the hook.
- AI `coding-standards` rules and `pr-review` skill.
