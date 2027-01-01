#!/usr/bin/env bash
# @description 收尾状态复核：确认 kind 集群 Flink/Kafka/ES 生产集群与业务 Deployment 已恢复健康，
#              且 WSL Docker / Compose 单机与集群测试容器均已清理、部署配置仍可解析（保留 WSL docker 部署能力）。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 12:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/180-verify-final-state.sh
# @dependencies kubectl(kind-cilium-lab)、WSL docker compose
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. kind car-monit pods ====="
kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>/dev/null | grep -vE 'Completed' | awk '{print $1, $2, $3}'

echo "===== 2. kafka-ha quorum / es-ha health ====="
kubectl --context "$CTX" -n "$NS" exec kafka-ha-0 -c kafka -- \
  /opt/kafka/bin/kafka-metadata-quorum.sh --bootstrap-server kafka-ha-0:9092 describe --status 2>&1 | grep -E 'ClusterId|LeaderId|CurrentVoters' | head -4
kubectl --context "$CTX" -n "$NS" exec es-ha-0 -c es -- curl -s -m 5 http://127.0.0.1:9200/_cluster/health 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print('es_status=',d.get('status'),'nodes=',d.get('number_of_nodes'),'shards=',d.get('active_shards'))" 2>/dev/null

echo "===== 3. kind Flink HA job ====="
LEADER=$(kubectl --context "$CTX" -n "$NS" get cm car-monit-flink-cluster-config-map \
  -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
JPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$LEADER" '$6==ip {print $1}')
echo "leader_ip=$LEADER leader_jm=$JPOD"
kubectl --context "$CTX" -n "$NS" exec "$JPOD" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([(j.get('jid'), j.get('state'), j.get('tasks')) for j in d.get('jobs',[])])" 2>/dev/null || true

echo "===== 4. WSL docker compose configs valid ====="
cd /srv/compose/wsl-services && docker compose -f docker-compose.yml config --services 2>&1 | tr '\n' ' '; echo
for f in /srv/compose/wsl-ha/*.yml; do
  docker compose -f "$f" config --services >/dev/null 2>&1 && echo "OK $(basename "$f"): $(docker compose -f "$f" config --services 2>/dev/null | tr '\n' ' ')" || echo "INVALID $f"
done

echo "===== 5. WSL containers state (no leftover test clusters) ====="
docker ps -a --format '{{.Names}}\t{{.Status}}' | grep -E 'kafka4\.4|es9|wsl-kafka-ha|wsl-es-ha|wsl-flink' || echo "(no matched containers)"
echo "--- running non-kind containers ---"
docker ps --format '{{.Names}} {{.Status}}' | grep -v '^cilium-lab' || true
free -m | head -2
