#!/usr/bin/env bash
# @description WSL 重启后自动恢复与复核（T13）：
#              1) 等待 kind 节点 Ready；
#              2) 检查 Redis Cluster 6 节点 cluster_state，非 ok 时自动执行 136-repair-cluster-meet.sh 重做 MEET
#                 （Pod IP 在重启后会变化，旧 nodes.conf 里的地址失效导致 CLUSTERDOWN，进而 backend CrashLoop）；
#              3) 重建 backend Pod 等待就绪，校验 Kafka/ES/Flink/metrics-server/Lakehouse（RustFS S3）/全部 Pod 状态。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:22:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/211-post-reboot-health.sh
# @dependencies WSL openEuler 24.03、kubectl(kind-cilium-lab)、136-repair-cluster-meet.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
k() { kubectl --context "$CTX" "$@"; }
REPAIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh

echo "===== 0. wait nodes Ready & Redis Cluster auto-repair ====="
for i in $(seq 1 30); do
  ready=$(k get nodes --no-headers 2>/dev/null | awk '$2=="Ready"' | wc -l | tr -d ' ')
  [ "$ready" = "3" ] && break
  echo "[$((i*2-2))s] nodes_ready=$ready/3"
  sleep 2
done
cluster_ok=0
for i in $(seq 1 10); do
  ok=0; states=""
  for n in 0 1 2 3 4 5; do
    s=$(k -n "$NS" exec "redis-cluster-$n" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep '^cluster_state:' | cut -d: -f2)
    states="$states ${s:-unknown}"
    [ "$s" = "ok" ] && ok=$((ok+1))
  done
  echo "[$i] redis_cluster_states:$states"
  if [ "$ok" = "6" ]; then cluster_ok=1; break; fi
  sleep 2
done
if [ "$cluster_ok" != "1" ]; then
  echo "Redis Cluster not ok -> run 136 repair (CLUSTER MEET all pairs)"
  bash "$REPAIR"
fi

k -n "$NS" delete pod -l app=car-monit-backend --ignore-not-found >/dev/null 2>&1 || true
for i in $(seq 1 60); do
  r=$(k -n "$NS" get deploy car-monit-backend -o jsonpath='{.status.readyReplicas}' 2>/dev/null)
  echo "[$((i*2-2))s] backend_ready=${r:-0}"
  [ "${r:-0}" = "1" ] && break
  sleep 2
done

echo "===== non-running pods ====="
k get pods -A --no-headers 2>/dev/null | awk '$4!="Running" && $4!="Completed" {print $1, $2, $3, $4}' | head -15

echo "===== kafka ====="
k -n "$NS" exec kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-metadata-quorum.sh --bootstrap-server kafka-ha-0:9092 describe --status 2>&1 | grep -E 'LeaderId|CurrentVoters' | head -2
echo "===== es ====="
k -n "$NS" exec es-ha-0 -c es -- curl -s -m 5 http://127.0.0.1:9200/_cluster/health 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print('status=',d.get('status'),'nodes=',d.get('number_of_nodes'))" 2>/dev/null || echo es_query_failed

echo "===== flink HA job ====="
L=$(k -n "$NS" get cm car-monit-flink-cluster-config-map -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
JP=$(k -n "$NS" get pods -l component=jobmanager -o jsonpath="{range .items[?(@.status.podIP=='$L')]}{.metadata.name}{end}" 2>/dev/null)
echo "leader_ip=$L leader_jm=$JP"
k -n "$NS" exec "$JP" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([(j.get('state'), j.get('tasks')) for j in d.get('jobs',[])])" 2>/dev/null || true

echo "===== metrics-server ====="
k get apiservice v1beta1.metrics.k8s.io -o jsonpath='metrics_api_available={.status.conditions[?(@.type=="Available")].status}'; echo
k top pods -n "$NS" --no-headers 2>&1 | head -6

echo "===== lakehouse api / rustfs ====="
AP=$(k -n lakehouse get pods -l app=lakehouse-api --no-headers 2>/dev/null | awk '$3=="Running"{print $1}' | head -1)
k -n lakehouse exec "$AP" -- python -c "
import urllib.request as u, json
r=u.Request('http://127.0.0.1:8080/v1/status', headers={'X-Internal-Token':'local-dev-token-0123456789abcdef0123456789abcdef'})
d=json.load(u.urlopen(r, timeout=5))
print('healthz=', u.urlopen('http://127.0.0.1:8080/healthz', timeout=5).status, 'location=', (d.get('table') or {}).get('location'), 'snapshots=', (d.get('table') or {}).get('snapshots'))
" 2>/dev/null || echo lakehouse_query_failed
RF=$(k -n lakehouse get pods -l app=rustfs --no-headers 2>/dev/null | awk '$3=="Running"{print $1}' | head -1)
echo "rustfs_pod=${RF:-none} buckets=$(k -n lakehouse exec "$RF" -- sh -c 'ls /data 2>/dev/null | tr "\n" ","' 2>/dev/null)"

echo "===== deployments ====="
k -n "$NS" get deploy --no-headers 2>/dev/null | awk '{print $1,$2,$3}' | tail -15
k -n lakehouse get deploy --no-headers 2>/dev/null | awk '{print $1,$2,$3}'
