#!/usr/bin/env bash
set -euo pipefail
SRC=/mnt/d/work/runtime-logs/wsl-prod-ha
DST=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha
cp "$SRC/WSL-FRONT-NEW-PROD-HA-DEPLOY.md" /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md
for f in build-api.sh build-api-jdk21.sh start-services.sh apply-lakehouse-dict-tables.sh check-api-lakehouse.sh verify-api-lakehouse.sh; do
  cp "$SRC/$f" "$DST/$f"
done
for f in api-build-lakehouse.log verify-api-lakehouse.out crud-e2e-after-lakehouse.out; do
  cp "$SRC/$f" "$DST/evidence/$f"
done
cd /mnt/d/work/IdeaProjects/car-monit-backend-new
git add runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md runtime-logs/wsl-prod-ha
git add -f runtime-logs/wsl-prod-ha/evidence/api-build-lakehouse.log
git status --short | grep -E 'wsl-prod-ha|WSL-FRONT' | head -30
