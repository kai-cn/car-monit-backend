#!/usr/bin/env bash
set -euo pipefail
SRC=/mnt/d/work/runtime-logs/wsl-prod-ha
DST=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha
mkdir -p "$DST/evidence" "$DST/e2e" "$DST/front-new-deploy"
cp "$SRC/WSL-FRONT-NEW-PROD-HA-DEPLOY.md" /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md
for f in build-backend.sh build-api.sh start-services.sh apply-api-fixes.sh purge-redis-queue.sh check-services.sh verify-services.sh status.sh cleanup-config-row.sh; do
  cp "$SRC/$f" "$DST/$f"
done
for f in front-build.log backend-build.log api-build.log setup-ha-final.log failover-test-final.log crud-e2e-final2.out status-final2.out; do
  cp "$SRC/$f" "$DST/evidence/$f"
done
cp "$SRC/e2e/artifacts/crud-e2e-result.json" "$DST/evidence/crud-e2e-result.json"
cp "$SRC/e2e/crud-e2e.js" "$SRC/e2e/login-probe.js" "$SRC/e2e/package.json" "$DST/e2e/"
cp -a /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/. "$DST/front-new-deploy/"
chmod 0644 "$DST"/*.sh "$DST/e2e"/* "$DST/evidence"/* 2>/dev/null || true
find "$DST" -type f -printf '%P %s\n' | sort
