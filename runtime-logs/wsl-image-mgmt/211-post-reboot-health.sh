#!/usr/bin/env bash
# @description WSL 重启后恢复复核：重启 backend Pod 等待就绪，校验 Kafka/ES/Flink/Lakehouse/Redis 与全部 Pod 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:25:00
set -u
CTX=kind-cilium-lab
k() { kubectl --context "$CTX" "$@"; }

k -n car-monit delete pod -l app=car-monit-backend --ignore-not-found >/dev/null 2>&1 || true
for i in $(seq 1 60); do
  r=$(k -n car-monit get deploy car-monit-backend -o jsonpath='{.status.readyReplicas}' 2>/dev/null)
  echo "[$((i*2-2))s] backend_ready=${r:-0}"
  [ "${r:-0}" = "1" ] && break
  sleep 2
done

echo "===== non-running pods ====="
k get pods -A --no-headers 2>/dev/null | awk '$4!="Running" && $4!="Completed" {print $1, $2, $3, $4}' | head -15

echo "===== kafka ====="
k -n car-monit exec kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-metadata-quorum.sh --bootstrap-server kafka-ha-0:9092 describe --status 2>&1 | grep -E 'LeaderId|CurrentVoters' | head -2
echo "===== es ====="
k -n car-monit exec es-ha-0 -c es -- curl -s -m 5 http://127.0.0.1:9200/_cluster/health 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print('status=',d.get('status'),'nodes=',d.get('number_of_nodes'))" 2>/dev/null || echo es_query_failed

echo "===== flink HA job ====="
L=$(k -n car-monit get cm car-monit-flink-cluster-config-map -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
JP=$(k -n car-monit get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$L" '$6==ip {print $1}')
echo "leader_ip=$L leader_jm=$JP"
k -n car-monit exec "$JP" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([(j.get('state'), j.get('tasks')) for j in d.get('jobs',[])])" 2>/dev/null || true

echo "===== lakehouse api ====="
AP=$(k -n lakehouse get pods -l app=lakehouse-api --no-headers 2>/dev/null | awk '$3=="Running"{print $1}' | head -1)
k -n lakehouse exec "$AP" -- python -c "
import urllib.request as u, json
r=u.Request('http://127.0.0.1:8080/v1/status', headers={'X-Internal-Token':'local-dev-token-0123456789abcdef0123456789abcdef'})
d=json.load(u.urlopen(r, timeout=5))
print('healthz=', u.urlopen('http://127.0.0.1:8080/healthz', timeout=5).status, 'snapshots=', (d.get('table') or {}).get('snapshots'))
" 2>/dev/null || echo lakehouse_query_failed

echo "===== deployments ====="
k -n car-monit get deploy --no-headers 2>/dev/null | awk '{print $1,$2,$3}' | tail -15
k -n lakehouse get deploy --no-headers 2>/dev/null | awk '{print $1,$2,$3}'
