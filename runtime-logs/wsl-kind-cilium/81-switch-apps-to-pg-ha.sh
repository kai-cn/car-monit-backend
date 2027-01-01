#!/usr/bin/env bash
# @description 将 backend/api/Flink/备份 CronJob 切换到 CNPG 高可用 -rw 服务并等待滚动更新完成
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/81-switch-apps-to-pg-ha.sh
# @dependencies CNPG 集群 car-monit-pg-ha 健康；dump 已恢复；内存受限时 api/backend 保持 1 副本
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "===== 1. apply updated manifests ====="
# NOTE: 仓库清单按 HA 设计为 replicas: 2，但本机 WSL 内存 11Gi 紧张，应用时降为 1 副本（与 73-scale1-pf.sh 现状一致）
sed 's/^  replicas: 2$/  replicas: 1/' "$BASE/k8s/10-api.yaml" | kubectl --context "$CTX" apply -f - 2>&1
sed 's/^  replicas: 2$/  replicas: 1/' "$BASE/k8s/11-backend.yaml" | kubectl --context "$CTX" apply -f - 2>&1
kubectl --context "$CTX" apply -f "$BASE/k8s/40-flink-job.yaml" 2>&1
kubectl --context "$CTX" apply -f "$BASE/k8s/41-flink-cdc.yaml" 2>&1
kubectl --context "$CTX" apply -f "$BASE/k8s/42-flink-search-sync.yaml" 2>&1
kubectl --context "$CTX" apply -f "$BASE/k8s/65-pg-backup.yaml" 2>&1

echo "===== 2. rollout status ====="
for d in car-monit-api car-monit-backend car-monit-flink-job car-monit-flink-cdc car-monit-flink-search-sync; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" rollout status "deploy/$d" --timeout=240s 2>&1
done

echo "===== 3. pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1

echo "===== 4. cnpg connections ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -d traffic -At -c "
select coalesce(application_name,'-')||' | '||coalesce(client_addr::text,'local')||' | '||state||' | '||count(*)
from pg_stat_activity where datname='traffic' group by 1,2,3 order by 1;" 2>&1
