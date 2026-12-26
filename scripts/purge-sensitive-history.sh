#!/usr/bin/env bash
set -euo pipefail

# Safe, dry-run-by-default git history purge helper for SIP-Handler.
# Removes tracked build artifacts, signing keys, and credential files from all commits.
# Never force-pushes automatically.

REPO_ROOT="$(git rev-parse --show-toplevel)"
cd "$REPO_ROOT"

EXECUTE=false
REPLACE_TEXT_FILE=""

usage() {
  cat <<'EOF'
Usage: scripts/purge-sensitive-history.sh [--execute] [--replace-text <file>]

Options:
  --execute              Perform backup + git filter-repo history rewrite locally.
                         Without this flag, runs in dry-run inspection mode only.
  --replace-text <file>  Optional git-filter-repo --replace-text rules file stored
                         outside the repo (e.g., to scrub historical audit commits).
  -h, --help             Show this help message.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --execute)
      EXECUTE=true
      shift
      ;;
    --replace-text)
      REPLACE_TEXT_FILE="${2:-}"
      if [[ -z "$REPLACE_TEXT_FILE" || ! -f "$REPLACE_TEXT_FILE" ]]; then
        echo "ERROR: --replace-text requires an existing file path." >&2
        exit 1
      fi
      shift 2
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      echo "ERROR: Unknown option: $1" >&2
      usage
      exit 1
      ;;
  esac
done

PURGE_PATHS=(
  "SIPManagementNewMVVM/bin/"
  "SIPManagementNewMVVM/obj/"
  "SIPManagementNewMVVM/publish/"
  "SIPManagementNewMVVM/SIPManagementNewMVVM_TemporaryKey.pfx"
  "SIPManagementNewMVVM/SIPManagementNewMVVM.csproj.user"
  ".vs/"
  "packages/"
  "account.txt"
  "user_agent.txt"
)

SDK_SRC="SIPManagementNewMVVM/bin/Debug/OzekiSDK.dll"
SDK_DST="lib/OzekiSDK.dll"
ORIGIN_URL="$(git remote get-url origin 2>/dev/null || true)"
TIMESTAMP="$(date +%Y%m%d_%H%M%S)"
BACKUP_BUNDLE="${REPO_ROOT}/../SIP-Handler-backup-${TIMESTAMP}.bundle"

echo "=== SIP-Handler History Purge Preflight ==="
echo "Repository : $REPO_ROOT"
echo "Mode       : $([[ "$EXECUTE" == true ]] && echo "EXECUTE (rewrites local history)" || echo "DRY-RUN (read-only)")"
echo "Origin URL : ${ORIGIN_URL:-<none>}"
echo "Backup path: $BACKUP_BUNDLE"
echo ""

if [[ -f "$SDK_DST" ]]; then
  echo "[OK] Local SDK already preserved at $SDK_DST"
elif [[ -f "$SDK_SRC" ]]; then
  echo "[INFO] SDK found at $SDK_SRC (will copy to $SDK_DST before purge)"
else
  echo "[WARN] OzekiSDK.dll not found at $SDK_DST or $SDK_SRC"
fi

echo ""
echo "Paths scheduled for removal across all commits:"
for p in "${PURGE_PATHS[@]}"; do
  count="$(git ls-files "$p" | wc -l | tr -d ' ')"
  echo "  - $p ($count currently tracked in HEAD)"
done

if [[ -n "$REPLACE_TEXT_FILE" ]]; then
  echo "Additional text replacement rules: $REPLACE_TEXT_FILE"
fi

if [[ "$EXECUTE" != true ]]; then
  echo ""
  echo "Dry-run complete. No git history was modified."
  echo "To run the local history purge:"
  echo "  1. Rotate live SIP passwords in your VoIP provider portals first."
  echo "  2. Commit or stash all local changes so working tree is clean."
  echo "  3. Install git-filter-repo (e.g., pipx install git-filter-repo or sudo apt install git-filter-repo)."
  echo "  4. Re-run: scripts/purge-sensitive-history.sh --execute"
  exit 0
fi

if ! command -v git-filter-repo >/dev/null 2>&1; then
  echo "ERROR: git-filter-repo is not installed. On Ubuntu/Debian (PEP 668), install via 'pipx install git-filter-repo' or 'sudo apt install -y git-filter-repo'." >&2
  exit 1
fi

if [[ -n "$(git status --porcelain)" ]]; then
  echo "ERROR: Working tree is not clean. Commit or stash changes before rewriting history." >&2
  exit 1
fi

if [[ ! -f "$SDK_DST" && -f "$SDK_SRC" ]]; then
  mkdir -p lib
  cp "$SDK_SRC" "$SDK_DST"
  echo "[OK] Copied $SDK_SRC -> $SDK_DST"
fi

echo "[STEP 1/3] Creating full backup bundle at $BACKUP_BUNDLE ..."
git bundle create "$BACKUP_BUNDLE" --all

FILTER_ARGS=(--force --invert-paths)
for p in "${PURGE_PATHS[@]}"; do
  FILTER_ARGS+=(--path "$p")
done

echo "[STEP 2/3] Running git filter-repo to purge sensitive & artifact paths ..."
git filter-repo "${FILTER_ARGS[@]}"

if [[ -n "$REPLACE_TEXT_FILE" ]]; then
  echo "[STEP 2b/3] Applying --replace-text rules from $REPLACE_TEXT_FILE ..."
  git filter-repo --force --replace-text "$REPLACE_TEXT_FILE"
fi

echo "[STEP 3/3] Verifying purged paths no longer exist in git history ..."
REMAINING="$(git log --all --name-only --pretty=format: | sort -u | grep -E '^SIPManagementNewMVVM/(bin|obj|publish)/|^SIPManagementNewMVVM/(SIPManagementNewMVVM_TemporaryKey\.pfx|SIPManagementNewMVVM\.csproj\.user)$|^(\.vs|packages)/|^(account|user_agent)\.txt$' || true)"
if [[ -n "$REMAINING" ]]; then
  echo "WARN: Some matching objects remain:" >&2
  echo "$REMAINING" | head -n 20 >&2
  exit 1
fi

echo "[OK] History purge verified clean."
echo ""
echo "Next manual steps (NOT run automatically):"
if [[ -n "$ORIGIN_URL" ]]; then
  echo "  git remote add origin \"$ORIGIN_URL\""
  echo "  git fetch origin"
fi
echo "  git log --stat -n 5"
echo "  git push --force-with-lease --set-upstream origin main"
