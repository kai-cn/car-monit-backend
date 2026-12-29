#!/usr/bin/env bash
set -uo pipefail
echo "=== /mnt ==="
ls /mnt/
echo "=== java procs ==="
pgrep -af 'ruoyi-admin|pro-business-api' || true
echo "=== listen ports ==="
python3 - <<'PY'
import re
seen={}
for f in ('/proc/net/tcp','/proc/net/tcp6'):
    try:
        lines=open(f).read().splitlines()[1:]
    except Exception:
        continue
    for l in lines:
        p=l.split()
        if p[3]!='0A': continue
        port=int(p[1].split(':')[1],16)
        seen.setdefault(port,0)
for k in sorted(seen): print(k)
PY
echo "=== user-nginx ==="
docker inspect user-nginx --format '{{.NetworkSettings.Networks}} | {{.Config.Image}} | {{.HostConfig.NetworkMode}}' 2>&1
echo "=== cmt-pg18 ==="
docker inspect cmt-pg18 --format '{{json .Config.Env}}' 2>&1
echo; docker port cmt-pg18 2>&1
docker inspect cmt-pg18 --format '{{json .NetworkSettings.Networks}} | {{.HostConfig.NetworkMode}} | {{json .Mounts}}' 2>&1
echo "=== pg dbs ==="
docker exec cmt-pg18 psql -U postgres -Atc "select datname from pg_database order by 1" 2>&1 | head -40
echo "=== api target ==="
ls -la /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/ 2>&1
find /mnt/d/work/IdeaProjects/car-monit-api -maxdepth 4 -name '*.jar' -printf '%p %s %TY-%Tm-%Td %TH:%TM\n' 2>/dev/null | head -20
echo "=== compose ==="
ls -la /srv/compose/wsl-services/ 2>&1
sed -n '1,260p' /srv/compose/wsl-services/docker-compose.yml 2>&1
echo "=== api config files ==="
find /mnt/d/work/IdeaProjects/car-monit-api -maxdepth 4 \( -name 'application*.yml' -o -name 'application*.properties' \) -printf '%p\n' 2>/dev/null | head -30
echo "=== backend log tail ==="
tail -n 20 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-local.log 2>&1
