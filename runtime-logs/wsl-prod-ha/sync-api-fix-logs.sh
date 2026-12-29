#!/usr/bin/env bash
set -euo pipefail
SRC=/mnt/d/work/runtime-logs/wsl-prod-ha
DST=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha
cp "$SRC/WSL-FRONT-NEW-PROD-HA-DEPLOY.md" /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md
for f in start-services.sh apply-snapshot-index.sh diag-unauth-curl.sh diag-snapshot.sh diag-fix-evidence.sh verify-api-lakehouse.sh; do
  cp "$SRC/$f" "$DST/$f"
  chmod 0644 "$DST/$f"
done
cp "$SRC/e2e/diag-backend-e2e-query.js" "$DST/e2e/diag-backend-e2e-query.js"
for f in apply-snapshot-index.out diag-fix-evidence.out crud-e2e-after-fix.out diag-backend-e2e-query3.out; do
  cp "$SRC/$f" "$DST/evidence/$f"
  chmod 0644 "$DST/evidence/$f"
done
cd /mnt/d/work/IdeaProjects/car-monit-backend-new
git add runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md runtime-logs/wsl-prod-ha
git add -f runtime-logs/wsl-prod-ha/evidence/apply-snapshot-index.out runtime-logs/wsl-prod-ha/evidence/diag-fix-evidence.out runtime-logs/wsl-prod-ha/evidence/crud-e2e-after-fix.out runtime-logs/wsl-prod-ha/evidence/diag-backend-e2e-query3.out
git status --short | grep -E 'wsl-prod-ha|WSL-FRONT' | head -30
