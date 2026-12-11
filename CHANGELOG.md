# Changelog

All notable changes to this package are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this package adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
