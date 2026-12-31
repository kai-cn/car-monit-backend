#!/usr/bin/env bash
# @description 探测 kind 网关到宿主 Postgres/Redis 的连通性、现有应用启动日志特征与健康端点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/23-plan-inspect2.sh
# @dependencies WSL 环境、kind 集群运行中
set -u
echo "== kind network =="
docker network inspect kind --format '{{json .IPAM.Config}}'
echo
echo "== node -> 172.19.0.1:5433/6379 =="
for hp in 5433 6379; do
  docker exec cilium-lab-worker sh -c "timeout 3 bash -c '</dev/tcp/172.19.0.1/$hp' >/dev/null 2>&1 && echo 'node->172.19.0.1:$hp OPEN' || echo 'node->172.19.0.1:$hp CLOSED'" 2>&1 || true
done
echo
echo "== test pod connectivity to host DB/Redis =="
kubectl --context kind-cilium-lab -n default delete pod nettest --ignore-not-found >/dev/null 2>&1 || true
kubectl --context kind-cilium-lab -n default run nettest --image=docker.io/bats/bats:1.14.0 --restart=Never --command -- bash -c 'for hp in 172.19.0.1:5433 172.19.0.1:6379; do (timeout 3 bash -c "</dev/tcp/${hp/:/\/}" >/dev/null 2>&1 && echo "$hp OPEN") || echo "$hp CLOSED"; done; sleep 5' 2>&1
sleep 6
kubectl --context kind-cilium-lab -n default logs nettest 2>&1 | head -5
kubectl --context kind-cilium-lab -n default delete pod nettest --ignore-not-found >/dev/null 2>&1 || true
echo
echo "== existing api/backend startup log hints =="
ls -lh /srv/car-monit/logs/api/api-prod.log /srv/car-monit/logs/backend/backend-prod.log 2>&1
grep -a -E 'Started |Tomcat started|ERROR' /srv/car-monit/logs/api/api-prod.log 2>/dev/null | tail -5 | cut -c1-220
grep -a -E 'Started |Tomcat started|ERROR' /srv/car-monit/logs/backend/backend-prod.log 2>/dev/null | tail -5 | cut -c1-220
