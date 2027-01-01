#!/usr/bin/env bash
# @description PG HA + Redis Cluster 落地前置侦察：集群状态、CPU 热点、backend Redis 集群配置格式、CNPG 版本/镜像可用性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/72-ha2-recon.sh
set -u
CTX=kind-cilium-lab
echo "== pods not ready =="
kubectl --context "$CTX" get pods -A --no-headers | grep -vE 'Running|Completed' | head -8
echo
echo "== per-pod CPU/mem (worker, top 12) =="
docker exec cilium-lab-worker crictl stats 2>/dev/null | awk 'NR<=2 || /pod/' | sort -t$'\t' -k3 -rh 2>/dev/null | head -12 || docker exec cilium-lab-worker crictl stats | head -14
echo
echo "== backend redis cluster config format =="
grep -rn --include='*.java' --include='*.yml' -iE 'REDISCLUSTER_CLUSTERNODES|clusterNodes|CLUSTER_NODES' /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/src /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-framework/src 2>/dev/null | head -12
grep -rn --include='*.java' -iE 'REDISCLUSTER' /mnt/d/work/IdeaProjects/car-monit-backend-new 2>/dev/null | grep -v target | head -12
echo
echo "== flink tools redis cluster support? =="
grep -rn --include='*.java' --include='*.py' -iE 'redis.*(cluster|CLUSTER_NODES)' /mnt/d/work/IdeaProjects/car-monit-api/car-monit-flink 2>/dev/null | grep -v target | head -8
echo
echo "== CNPG latest release =="
curl -sS -m 15 https://api.github.com/repos/cloudnative-pg/cloudnative-pg/releases/latest | grep -m1 '"tag_name"'
echo
echo "== CNPG PG18 image tag check =="
docker manifest inspect ghcr.io/cloudnative-pg/postgresql:18-bookworm >/dev/null 2>&1 && echo "18-bookworm OK" || echo "18-bookworm MISSING"
docker manifest inspect ghcr.io/cloudnative-pg/postgresql:18 >/dev/null 2>&1 && echo "18 OK" || echo "18 MISSING"
echo
free -h
