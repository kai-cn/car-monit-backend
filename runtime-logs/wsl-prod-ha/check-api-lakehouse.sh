#!/usr/bin/env bash
set -uo pipefail
LOG=/mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
echo "--- started/port ---"
grep -a -n -E 'Tomcat started|Started Ec|Application .* running|APPLICATION FAILED|ERROR' "$LOG" | head -20 | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-220
echo "--- port ---"
(echo >/dev/tcp/127.0.0.1/9902) >/dev/null 2>&1 && echo 9902=OPEN || echo 9902=closed
echo "--- unit ---"
systemctl is-active car-monit-api
echo "--- capabilities probe ---"
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' /srv/env/wsl-prod.env)"
curl -sS -m 8 -H "X-Internal-Token: $TOKEN" -w '\nHTTP=%{http_code}\n' http://127.0.0.1:9902/api/v3/export/capabilities | head -c 600; echo
echo "--- log size / tail ---"
ls -lh "$LOG"
tail -n 8 "$LOG" | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-200
