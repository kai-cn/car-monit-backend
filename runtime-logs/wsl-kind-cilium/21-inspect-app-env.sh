#!/usr/bin/env bash
# @description 脱敏查看 /srv/env/wsl-prod.env 的变量名与连接地址，确认 build 工具、现有 jar 与 DB/Redis 可达性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/21-inspect-app-env.sh
# @dependencies WSL 现有运行环境
set -u
echo "== env keys & masked values (secret-ish masked) =="
if sudo test -f /srv/env/wsl-prod.env; then
  sudo cat /srv/env/wsl-prod.env | sed -E 's/^([^#=]*(PASSWORD|SECRET|TOKEN|KEY|PASS)[^=]*)=(.*)$/\1=***masked***/I; s/^([^#=]*(PASSWORD|SECRET|TOKEN|KEY|PASS)[^=]*)=(.*)$/\1=***masked***/I' | head -120
else
  ls -l /srv/env 2>&1 | head
fi
echo
echo "== build tools =="
ls -d /usr/lib/jvm/* 2>/dev/null
which java mvn docker 2>&1
java -version 2>&1 | head -2
mvn -version 2>&1 | head -3
echo
echo "== existing jars and build dir =="
ls -lh /srv/car-monit/runtime/api /srv/car-monit/runtime/backend
find /srv/car-monit/build -maxdepth 2 -type f 2>/dev/null | head -20
echo
echo "== listening ports summary =="
for p in 9902 9989 5432 3307 6379 9200 9092; do
  hex=$(printf '%04X' "$p")
  cnt=$(grep -c ":$hex " /proc/net/tcp 2>/dev/null || true)
  echo "port $p listen_entries=$cnt"
done
echo
echo "== docker containers (ports) =="
docker ps --format '{{.Names}} | {{.Ports}}'
