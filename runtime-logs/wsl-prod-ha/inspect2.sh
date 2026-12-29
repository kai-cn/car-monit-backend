#!/usr/bin/env bash
set -uo pipefail
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
echo "=== api config files ==="
find "$ROOT_A" -path '*/target' -prune -o \( -name 'application*.yml' -o -name 'application*.properties' \) -print 2>/dev/null | head -30
echo "=== api config content ==="
for f in $(find "$ROOT_A/pro-business-api/src/main/resources" -maxdepth 2 -type f \( -name 'application*.yml' -o -name 'application*.properties' \) 2>/dev/null); do echo "--- $f"; cat "$f"; done
echo "=== backend config ==="
for f in $(find "$ROOT_B/ruoyi-admin/src/main/resources" -maxdepth 1 -type f \( -name 'application*.yml' -o -name 'application*.properties' \) 2>/dev/null); do echo "--- $f"; sed -n '1,220p' "$f"; done
echo "=== wsl doc pg18 sections ==="
grep -n -E 'cmt-pg18|traffic|jl_data01|9902|9989' "$ROOT_B/docs/WSL-共享开发环境说明.md" | head -80
echo "=== api git log ==="
cd "$ROOT_A" && git log -8 --oneline
echo "=== backend git log ==="
cd "$ROOT_B" && git log -8 --oneline
echo "=== api docker/deploy ==="
ls -la "$ROOT_A/docker" "$ROOT_A/deploy" 2>/dev/null
