#!/usr/bin/env bash
# @description 为 WSL Docker/Compose 实机测试腾挪内存：临时将 kind 集群中非测试目标的业务 Deployment
#              （api/backend/front/flink-cdc/search-sync）缩到 0，并保存原副本数到状态文件；restore 子命令按文件恢复。
#              仅调整 Deployment 副本，不动 StatefulSet（kafka-ha/es-ha/redis/pg）和 Flink HA Deployment。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 10:10:00
# @usage bash 171-kind-apps-scale.sh down|restore|show
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、jq 或 python3
set -u
CTX=kind-cilium-lab
NS=car-monit
STATE=/tmp/kind-app-replicas.tsv
DEPLS="car-monit-api car-monit-backend car-monit-front car-monit-flink-cdc car-monit-flink-search-sync"

case "${1:-show}" in
  down)
    : > "$STATE"
    for d in $DEPLS; do
      r=$(kubectl --context "$CTX" -n "$NS" get deploy "$d" -o jsonpath='{.spec.replicas}' 2>/dev/null)
      [ -z "$r" ] && continue
      echo "$d	$r" >> "$STATE"
      kubectl --context "$CTX" -n "$NS" scale deploy "$d" --replicas=0 2>&1 | tail -1
    done
    echo "saved state: $STATE"
    cat "$STATE"
    ;;
  restore)
    [ -f "$STATE" ] || { echo "no state file $STATE"; exit 2; }
    while IFS=$'\t' read -r d r; do
      [ -z "$d" ] && continue
      kubectl --context "$CTX" -n "$NS" scale deploy "$d" --replicas="$r" 2>&1 | tail -1
    done < "$STATE"
    ;;
  show)
    kubectl --context "$CTX" -n "$NS" get deploy --no-headers | awk '{print $1, $2}'
    ;;
  *)
    echo "usage: $0 down|restore|show"; exit 2 ;;
esac
free -m | head -2
