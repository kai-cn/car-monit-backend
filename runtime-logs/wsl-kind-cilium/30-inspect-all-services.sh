#!/usr/bin/env bash
# @description 清点 WSL 内 systemd 单元、docker 容器/compose 项目与宿主中间件，确定需要迁移到 Kind 的服务全集
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/30-inspect-all-services.sh
# @dependencies WSL systemd、docker
set -u
echo "== car-monit related systemd units =="
systemctl list-unit-files --type=service --no-pager --no-legend | grep -iE 'car-monit|monit|flink|lake|front|api|backend|dws|nginx' | head -30
echo "--- enabled ---"
systemctl list-unit-files --state=enabled --no-pager --no-legend | grep -iE 'car-monit|monit|flink|lake|front|api|backend|dws|nginx' | head -20
echo
echo "== running car-monit-ish services =="
systemctl list-units --type=service --no-pager --no-legend | grep -iE 'car-monit|monit|flink|lake|front|api|backend|dws|nginx' | head -20
echo
echo "== all docker containers (with compose labels & network) =="
docker ps -a --format '{{.Names}} | {{.Image}} | {{.Status}} | {{.Label "com.docker.compose.project"}} | {{.Label "com.docker.compose.service"}}' | head -40
echo
echo "== docker compose projects =="
docker compose ls -a 2>&1 | head -20
echo
echo "== compose files in known dirs =="
find /srv /home/dev -maxdepth 4 \( -name 'docker-compose*.yml' -o -name 'docker-compose*.yaml' -o -name 'compose*.yml' \) 2>/dev/null | head -30
echo
echo "== exported env/start scripts in /srv =="
ls -la /srv /srv/env /srv/car-monit/runtime 2>&1 | head -50
