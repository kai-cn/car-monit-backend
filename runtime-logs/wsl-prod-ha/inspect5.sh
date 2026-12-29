#!/usr/bin/env bash
set -uo pipefail
echo "=== os ==="
cat /etc/os-release | head -4
echo "=== ip addrs ==="
cat /proc/net/fib_trie 2>/dev/null | grep -E '^ +\|--' | awk '{print $2}' | sort -u | head -30
echo "=== tools ==="
for t in ip ss iptables nft socat curl wget dnf yum rpm nginx keepalived mvn java node npm npx chromium google-chrome firefox playwright; do printf '%-12s ' "$t"; command -v "$t" || echo MISSING; done
echo "=== java/mvn ==="
java -version 2>&1 | head -3; mvn -v 2>&1 | head -4
echo "=== docker images ==="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | head -50
echo "=== docker networks ==="
docker network ls
echo "=== user-nginx ==="
docker inspect user-nginx --format '{{json .Config.Mounts}} {{json .HostConfig.NetworkMode}} {{json .Config.Cmd}}' 2>&1
docker exec user-nginx sh -c 'ls -la /etc/nginx /etc/nginx/conf.d 2>/dev/null; cat /etc/nginx/conf.d/*.conf 2>/dev/null | head -80; cat /etc/nginx/nginx.conf | head -60' 2>&1
echo "=== nginx port 80 owner ==="
python3 - <<'PY'
import os,glob
inodes=set()
for f in ('/proc/net/tcp','/proc/net/tcp6'):
    for l in open(f).read().splitlines()[1:]:
        p=l.split()
        if p[3]=='0A' and int(p[1].split(':')[1],16)==80:
            inodes.add(p[9])
for pid in os.listdir('/proc'):
    if not pid.isdigit(): continue
    try:
        for fd in os.listdir(f'/proc/{pid}/fd'):
            tgt=os.readlink(f'/proc/{pid}/fd/{fd}')
            if tgt.startswith('socket:[') and tgt[8:-1] in inodes:
                with open(f'/proc/{pid}/cmdline') as f:
                    print(pid, f.read().replace('\0',' ')[:150])
                raise SystemExit
    except Exception: pass
PY
echo "=== playwright/browsers ==="
ls -d /home/dev/.cache/ms-playwright* 2>/dev/null || echo no-ms-playwright
ls /usr/bin/*chrom* /usr/bin/*firefox* 2>/dev/null || true
echo "=== npm node ==="
ls -la /home/dev/.nvm 2>/dev/null | head; command -v node || true
echo "=== memory ==="
free -h
