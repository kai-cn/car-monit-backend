#!/usr/bin/env bash
# @description 查看后台 ES 重放修复进展
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/64b-check-es-replay.sh
set -u
CTX=kind-cilium-lab
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null || echo "es_query_failed"
echo
kubectl --context "$CTX" -n car-monit get pods --no-headers -o wide | grep -E 'search-sync|car-monit-api|car-monit-es' | awk '{printf "%s %s %s\n",$1,$2,$3}'
echo
echo "== search-sync recent logs =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-search-sync --tail=10 2>&1 | tail -8 | cut -c1-200
