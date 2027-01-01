#!/usr/bin/env bash
# @description IP 固定后重启三个 kind 节点容器，等待 kubelet/Cilium/业务 Pod 全量恢复
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/62-restart-nodes-recover.sh
set -u
echo "== restart nodes (cp first) =="
docker restart cilium-lab-control-plane >/dev/null
sleep 5
docker restart cilium-lab-worker cilium-lab-worker2 >/dev/null
echo "nodes restarted, waiting..."
sleep 60
for i in $(seq 1 30); do
  notready=$(kubectl --context kind-cilium-lab get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "[poll $i] non-ready=$notready"
  [ "$notready" -le 2 ] && break
  # 每 5 轮清理一次仍未恢复的卡死 Pod
  if [ $((i % 5)) -eq 0 ] && [ "$notready" -gt 2 ]; then
    kubectl --context kind-cilium-lab get pods -A --no-headers | grep -vE 'Running|Completed' | awk '{print $1" "$2}' | while read -r ns p; do
      kubectl --context kind-cilium-lab -n "$ns" delete pod "$p" --force --grace-period=0 >/dev/null 2>&1 || true
    done
  fi
  sleep 12
done
echo
kubectl --context kind-cilium-lab get pods -A --no-headers | grep -vE 'Running|Completed' | head -8
echo
echo "== car-monit =="
kubectl --context kind-cilium-lab -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== ES docs =="
kubectl --context kind-cilium-lab -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=index,docs.count'" 2>&1 | head -4
echo "== PG trails =="
kubectl --context kind-cilium-lab -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting" 2>&1 | head -2
echo "== Kafka end offsets (sum) =="
kubectl --context kind-cilium-lab -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic device-raw-data --time latest 2>/dev/null | awk -F: '{s+=$3} END{print s}'
free -h | head -2
