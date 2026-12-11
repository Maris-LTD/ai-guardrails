#!/bin/sh
# Usage: sh pr-check.sh [--skip-unity] [base-branch]   (run from the Unity project root)
# Env: MARIS_BLAST_RADIUS_FILE = precomputed blast radius markdown (set by the Unity menu); otherwise computed here with grep.

OUT_DIR="Temp"
OUT="$OUT_DIR/maris-pr-review-context.md"
VALIDATOR="Maris.AIGuardrails.Editor.Validators.AssetReferenceValidator.ValidateFromCommandLine"
WORK="$(mktemp -d 2>/dev/null || echo "$OUT_DIR/maris-pr-work")"
mkdir -p "$WORK" "$OUT_DIR"
trap 'rm -rf "$WORK"' EXIT

git rev-parse --git-dir >/dev/null 2>&1 || { echo "pr-check: not inside a git repository." >&2; exit 2; }
[ -d Assets ] || { echo "pr-check: run from the Unity project root (folder containing Assets/)." >&2; exit 2; }

SKIP_UNITY=0
BASE=""
for arg in "$@"; do
  case "$arg" in
    --skip-unity) SKIP_UNITY=1 ;;
    *) BASE="$arg" ;;
  esac
done
if [ -z "$BASE" ]; then
  for candidate in origin/main main origin/develop develop; do
    if git rev-parse --verify --quiet "$candidate" >/dev/null; then
      BASE="$candidate"
      break
    fi
  done
fi
[ -n "$BASE" ] || { echo "pr-check: cannot detect base branch (tried origin/main, main, origin/develop, develop). Pass it as an argument." >&2; exit 2; }
git rev-parse --verify --quiet "$BASE" >/dev/null || { echo "pr-check: base '$BASE' does not exist." >&2; exit 2; }

RANGE="$BASE...HEAD"
git -c core.quotepath=false diff --relative --name-status "$RANGE" -- . > "$WORK/names.txt"
git -c core.quotepath=false diff --relative --stat "$RANGE" -- . ':(exclude)*.meta' > "$WORK/stat.txt"
awk -F'\t' '{ for (i = 2; i <= NF; i++) print $i }' "$WORK/names.txt" > "$WORK/changed_paths.txt"
MAX_CONTEXT_DIFF_LINES="${MAX_CONTEXT_DIFF_LINES:-1500}"
git -c core.quotepath=false diff --relative -U0 "$RANGE" -- . > "$WORK/full.diff"
git -c core.quotepath=false diff --relative -U0 "$RANGE" -- '*.cs' > "$WORK/cs.diff"

WARN="$WORK/warnings.txt"
: > "$WARN"
warn() { printf -- '- %s\n' "$1" >> "$WARN"; }

awk '
  /^\+\+\+ / { next }
  /^--- / { next }
  /^-/ {
    line = substr($0, 2)
    if (line ~ /\[SerializeField[^]]*\]/ && line ~ /[A-Za-z_][A-Za-z0-9_]*[ \t]*(;|=)/) { emit(line); pending = 0; next }
    if (line ~ /^[ \t]*\[SerializeField[^]]*\][ \t]*$/) { pending = 1; next }
    if (pending && line ~ /[A-Za-z_][A-Za-z0-9_]*[ \t]*(;|=)/) { emit(line) }
    pending = 0
    next
  }
  { pending = 0 }
  function emit(l,   t) {
    t = l
    sub(/[ \t]*=.*$/, "", t)
    sub(/[ \t]*;.*$/, "", t)
    sub(/^.*[ \t]/, "", t)
    if (t != "") print t
  }
' "$WORK/cs.diff" | sort -u > "$WORK/removed_fields.txt"

git -c core.quotepath=false diff --relative -U0 "$RANGE" -- '*.prefab' '*.unity' '*.asset' > "$WORK/yaml.diff"
git -c core.quotepath=false diff --relative --name-only "$RANGE" -- '*.prefab' '*.unity' '*.asset' > "$WORK/yaml_files.txt"

while IFS= read -r field; do
  [ -n "$field" ] || continue
  if grep -Eq "^\+.*(FormerlySerializedAs|MovedFrom).*\"?$field\"?" "$WORK/cs.diff" ||
     grep -Eq "^\+.*FormerlySerializedAs\(\"$field\"\)" "$WORK/cs.diff"; then
    continue
  fi
  if grep -Eq "^[-+][ ]*$field:" "$WORK/yaml.diff"; then
    continue
  fi
  if git grep -Eq "^[ ]*$field:" "$BASE" -- '*.prefab' '*.unity' '*.asset' 2>/dev/null; then
    warn "[SerializeField] '$field' removed/renamed in .cs but serialized data still exists in $BASE and no .prefab/.unity/.asset diff or [FormerlySerializedAs] covers it (data loss risk)."
  fi
done < "$WORK/removed_fields.txt"

grep -E '\.asmdef$' "$WORK/names.txt" | while IFS= read -r row; do
  status="${row%%	*}"
  path="${row##*	}"
  case "$status" in
    A) word="added" ;;
    D) word="deleted" ;;
    R*) word="renamed" ;;
    *) word="modified" ;;
  esac
  warn "asmdef $word: $path"
  git -c core.quotepath=false diff --relative -U0 "$RANGE" -- "$path" | grep -E '^[-+][[:space:]]*"[^"]+",?[[:space:]]*$' | sed 's/^/  /' >> "$WARN"
done

if grep -Eq '\.cs$' "$WORK/names.txt" && grep -Eq '\.(unity|prefab)$' "$WORK/names.txt"; then
  warn "mixed PR: C# code and scene/prefab files modified together"
fi

grep -E '(^|/)(Packages/manifest\.json|Packages/packages-lock\.json)$' "$WORK/names.txt" | while IFS= read -r row; do
  warn "package manifest changed: $row"
done
if git -c core.quotepath=false diff --relative -U0 "$RANGE" -- 'Packages/manifest.json' | grep -E '^\+[ ]*"[a-z0-9._-]+"[ ]*:' | grep -Ev '^\+\+\+' > "$WORK/newdeps.txt" && [ -s "$WORK/newdeps.txt" ]; then
  while IFS= read -r dep; do
    warn "dependency added/changed in manifest.json: ${dep#+}"
  done < "$WORK/newdeps.txt"
fi
grep -Ei '^A[[:space:]].*\.(dll|unitypackage|aar|jar)$' "$WORK/names.txt" | while IFS= read -r row; do
  warn "new binary dependency: $row"
done

{
  git -c core.quotepath=false diff --relative --name-only HEAD -- . ':(exclude)*.meta'
  git -c core.quotepath=false ls-files --others --exclude-standard -- . ':(exclude)*.meta'
} 2>/dev/null | sort -u > "$WORK/uncommitted.txt"
if [ -s "$WORK/uncommitted.txt" ]; then
  warn "uncommitted changes not covered by this review: $(wc -l < "$WORK/uncommitted.txt" | tr -d ' ') file(s)"
  sed 's/^/  /' "$WORK/uncommitted.txt" >> "$WARN"
fi

find_unity() {
  [ -n "$UNITY_EDITOR_PATH" ] && [ -x "$UNITY_EDITOR_PATH" ] && { echo "$UNITY_EDITOR_PATH"; return; }
  version=""
  [ -f ProjectSettings/ProjectVersion.txt ] && version="$(sed -n 's/^m_EditorVersion:[ ]*//p' ProjectSettings/ProjectVersion.txt | head -n 1 | tr -d '\r')"
  [ -n "$version" ] || return
  for path in \
    "/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe" \
    "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" \
    "$HOME/Unity/Hub/Editor/$version/Editor/Unity"; do
    [ -x "$path" ] && { echo "$path"; return; }
  done
}

git -c core.quotepath=false diff --relative "$RANGE" -- '*.cs' '*.asmdef' '*.json' '*.shader' '*.hlsl' '*.uss' '*.uxml' > "$WORK/code.diff"
CODE_DIFF_LINES="$(wc -l < "$WORK/code.diff" | tr -d ' ')"

blast_radius() {
  awk -F'\t' '$1 ~ /^[AMRC]/ && $NF ~ /\.cs$/ { print $NF }' "$WORK/names.txt" | sort -u > "$WORK/changed_cs.txt"
  : > "$WORK/guid_map.txt"
  : > "$WORK/guid_patterns.txt"
  : > "$WORK/guid_hits.txt"
  while IFS= read -r cs; do
    [ -f "$cs" ] && [ -f "$cs.meta" ] || continue
    guid="$(sed -n 's/^guid:[ ]*//p' "$cs.meta" | head -n 1 | tr -d '\r ')"
    [ -n "$guid" ] || continue
    printf '%s\t%s\n' "$guid" "$cs" >> "$WORK/guid_map.txt"
    printf 'guid: %s\n' "$guid" >> "$WORK/guid_patterns.txt"
  done < "$WORK/changed_cs.txt"
  if [ ! -s "$WORK/guid_map.txt" ]; then
    echo "No changed .cs files in this PR."
    return
  fi
  grep -rHoF -f "$WORK/guid_patterns.txt" --include='*.prefab' --include='*.unity' Assets 2>/dev/null | sort -u > "$WORK/guid_hits.txt"
  awk -F'\t' '
    NR == FNR { n++; guid[n] = $1; script[n] = $2; next }
    { hits[++h] = $0 }
    END {
      print "Scanned prefab/scene files for the GUID of each changed script."
      for (i = 1; i <= n; i++) {
        print "- `" script[i] "`"
        found = 0
        for (k = 1; k <= h; k++) {
          line = hits[k]
          if (substr(line, length(line) - 31) == guid[i]) {
            print "  - `" substr(line, 1, length(line) - 39) "`"
            found = 1
          }
        }
        if (!found) print "  - (no prefab/scene references this script)"
      }
    }' "$WORK/guid_map.txt" "$WORK/guid_hits.txt"
}

if [ -n "$MARIS_BLAST_RADIUS_FILE" ] && [ -s "$MARIS_BLAST_RADIUS_FILE" ]; then
  cp "$MARIS_BLAST_RADIUS_FILE" "$WORK/blast_radius.md"
else
  blast_radius > "$WORK/blast_radius.md"
fi

REPORT="$OUT_DIR/maris-validator-report.txt"
LOG="$OUT_DIR/maris-validator.log"
VALIDATION="Not run."
if [ "$SKIP_UNITY" -eq 1 ]; then
  if [ -s "$REPORT" ]; then
    VALIDATION="$(tr -d '\r' < "$REPORT")"
  else
    VALIDATION="Not run (--skip-unity and no $REPORT)."
  fi
elif [ -f Temp/UnityLockfile ]; then
  VALIDATION="Skipped: Unity Editor appears to have this project open (Temp/UnityLockfile exists). In the open Editor run Tools > Maris AI Guardrails > Prepare PR Review. If Unity is not actually running, delete Temp/UnityLockfile and re-run."
else
  UNITY_BIN="$(find_unity)"
  if [ -z "$UNITY_BIN" ]; then
    VALIDATION="Skipped: Unity executable not found. Set UNITY_EDITOR_PATH to the Unity binary and re-run."
  else
    echo "pr-check: running AssetReferenceValidator with $UNITY_BIN (log: $LOG) ..."
    rm -f "$LOG"
    "$UNITY_BIN" -batchmode -nographics -quit -projectPath "$(pwd)" -executeMethod "$VALIDATOR" -logFile "$LOG"
    CODE=$?
    if [ -f "$LOG" ]; then
      grep -F '[Maris AI Guardrails]' "$LOG" | sort -u | head -n 100 > "$WORK/validator.txt"
    else
      : > "$WORK/validator.txt"
    fi
    echo "pr-check: validator output:"
    if [ -s "$WORK/validator.txt" ]; then cat "$WORK/validator.txt"; else echo "(no [Maris AI Guardrails] lines in $LOG)"; fi
    if [ "$CODE" -eq 0 ]; then
      VALIDATION="PASS (exit 0)."
    else
      VALIDATION="FAIL (exit $CODE). Issues:"
      [ -s "$WORK/validator.txt" ] && VALIDATION="$VALIDATION
$(cat "$WORK/validator.txt")"
    fi
    printf '%s\n' "$VALIDATION" > "$REPORT"
  fi
fi

{
  echo "# Maris PR review context"
  echo
  echo "- Base: \`$BASE\`"
  echo "- Head: \`$(git rev-parse --abbrev-ref HEAD)\` @ \`$(git rev-parse --short HEAD)\`"
  echo "- Generated: $(date '+%Y-%m-%d %H:%M:%S')"
  echo
  echo "## Merge risk warnings"
  if [ -s "$WARN" ]; then cat "$WARN"; else echo "None detected."; fi
  echo
  echo "## Asset reference validation"
  printf '%s\n' "$VALIDATION" | awk -v changed="$WORK/changed_paths.txt" '
    BEGIN { while ((getline line < changed) > 0) inpr_set[line] = 1 }
    {
      line = $0
      text = line
      sub(/^- /, "", text)
      sub(/^\[Maris AI Guardrails\] /, "", text)
      i = index(text, " :: ")
      if (i == 0) { head[++h] = line; next }
      if (substr(text, 1, i - 1) in inpr_set) { inpr[++a] = line } else { outpr[++b] = line }
    }
    END {
      for (k = 1; k <= h; k++) print head[k]
      if (a + b == 0) exit
      print ""
      print "### Issues in PR files (" a + 0 ")"
      if (a == 0) print "None."
      for (k = 1; k <= a; k++) print inpr[k]
      print ""
      print "### Pre-existing issues outside PR (" b + 0 ")"
      if (b == 0) print "None."
      for (k = 1; k <= b; k++) print outpr[k]
      if (b > 0) print "(Not in files changed by this PR; see pr-review.md for when they still count.)"
    }'
  echo
  echo "## Blast Radius (Affected Prefabs & Scenes)"
  cat "$WORK/blast_radius.md"
  echo
  echo "## Changed files"
  echo '```'
  cat "$WORK/names.txt"
  echo '```'
  echo
  echo "## Diff stat"
  echo '```'
  cat "$WORK/stat.txt"
  echo '```'
  echo
  echo "## Code/config diff (.prefab, .unity, .asset, .meta are listed above only)"
  echo '```diff'
  head -n "$MAX_CONTEXT_DIFF_LINES" "$WORK/code.diff"
  echo '```'
  if [ "$CODE_DIFF_LINES" -gt "$MAX_CONTEXT_DIFF_LINES" ]; then
    echo
    echo "Truncated: showing $MAX_CONTEXT_DIFF_LINES of $CODE_DIFF_LINES diff lines. Read the rest with: git diff --relative $RANGE -- '*.cs' '*.asmdef' '*.json' '*.shader' '*.hlsl' '*.uss' '*.uxml'"
  fi
} > "$OUT"

echo "pr-check: wrote $OUT"
if [ -s "$WARN" ]; then
  echo "pr-check: $(grep -c '^- ' "$WARN") merge-risk warning(s):"
  cat "$WARN"
fi
echo "pr-check: next, open Claude Code in this project and run /pr-review"
exit 0
