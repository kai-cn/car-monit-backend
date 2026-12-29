#!/usr/bin/env bash
set -euo pipefail
SRC=/mnt/d/work/runtime-logs/wsl-prod-ha
DST=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha
cp "$SRC/WSL-FRONT-NEW-PROD-HA-DEPLOY.md" /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md
for f in sync-wsl-prod-env.ps1 sync-wsl-prod-env.cmd verify-idea-env.ps1; do
  cp "$SRC/$f" "$DST/$f"
  chmod 0644 "$DST/$f"
done
cd /mnt/d/work/IdeaProjects/car-monit-backend-new
git add runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md runtime-logs/wsl-prod-ha
git status --short | grep -E 'wsl-prod-ha|WSL-FRONT' | head -20
