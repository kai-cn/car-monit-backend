#!/usr/bin/env bash
# @description 部署规划前置探测：检查现有构建产物/缓存、kind 网络到 WSL 宿主 DB/Redis 的可达性、近期代码变更范围
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/22-plan-inspect.sh
# @dependencies WSL 环境、kind 集群运行中
set -u
echo "== build staging dirs =="
find /srv/car-monit/build -maxdepth 2 -type f 2>/dev/null | head -30
echo
echo "== maven local repo & settings =="
ls -d ~/.m2 ~/.m2/repository 2>&1 | head -3
ls -l ~/.m2/settings.xml 2>&1 | head -2
JAVA_HOME=/usr/lib/jvm/java-21 mvn -v 2>&1 | head -3
echo
echo "== kind network gateway & required host listeners =="
GATEWAY=$(docker network inspect kind -f '{{(index .IPAM.Config 0).Gateway}}')
echo "kind gateway=$GATEWAY"
for hp in 5433 6379; do
  docker exec cilium-lab-worker sh -c "timeout 3 bash -c '</dev/tcp/$GATEWAY/$hp' >/dev/null 2>&1 && echo 'node->$GATEWAY:$hp OPEN' || echo 'node->$GATEWAY:$hp CLOSED'" 2>&1 || true
done
echo
echo "== postgres / redis containers network =="
docker inspect -f '{{.Name}} network={{.HostConfig.NetworkMode}} ports={{.NetworkSettings.Ports}}' cmt-pg18 redis-single
echo
echo "== existing jars vs repo commits =="
ls -lh /srv/car-monit/runtime/api/pro-business-api-1.0.jar /srv/car-monit/runtime/backend/ruoyi-admin.jar
echo "backend jar manifest:"; unzip -p /srv/car-monit/runtime/backend/ruoyi-admin.jar META-INF/MANIFEST.MF 2>/dev/null | head -12
echo "api jar manifest:"; unzip -p /srv/car-monit/runtime/api/pro-business-api-1.0.jar META-INF/MANIFEST.MF 2>/dev/null | head -12
