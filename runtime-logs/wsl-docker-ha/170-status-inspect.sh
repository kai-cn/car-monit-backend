#!/usr/bin/env bash
# @description 采集当前环境状态：WSL 内存/交换、docker 容器资源、kind 集群各命名空间 Pod 与资源占用、car-monit 下 Kafka/ES/Flink 运行状态，
#              作为 Flink/Kafka/ES 生产集群落地报告与 WSL Docker/Compose 实机测试前的基线快照。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/170-status-inspect.sh
# @dependencies WSL openEuler 24.03、docker、kubectl(kind-cilium-lab)；只读脚本
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. free/swap ====="
free -m

echo "===== 2. docker ps (non-kind) ====="
docker ps -a --format '{{.Names}}\t{{.Status}}\t{{.Image}}' | sort

echo "===== 3. docker stats snapshot (kind nodes) ====="
docker stats --no-stream --format '{{.Name}}\t{{.MemUsage}}\t{{.CPUPerc}}' 2>/dev/null | head -20

echo "===== 4. kind namespaces + pods not running ====="
kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | awk '$4!="Running" && $4!="Completed" {print $1, $2, $4}'
echo "--- car-monit pods ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers 2>/dev/null | awk '{print $1, $3, $7}'

echo "===== 5. top pods (car-monit) ====="
kubectl --context "$CTX" top pods -n "$NS" --no-headers 2>&1 | head -30

echo "===== 6. top pods (other namespaces, top 20 by mem) ====="
kubectl --context "$CTX" top pods -A --no-headers 2>&1 | sort -k4 -h | tail -20

echo "===== 7. kafka quorum ====="
kubectl --context "$CTX" -n "$NS" exec kafka-ha-0 -c kafka -- \
  /opt/kafka/bin/kafka-metadata-quorum.sh --bootstrap-server kafka-ha-0:9092 describe --status 2>&1 | head -12

echo "===== 8. es health ====="
kubectl --context "$CTX" -n "$NS" exec es-ha-0 -c es -- sh -c \
  "curl -s 'http://127.0.0.1:9200/_cluster/health?pretty' 2>/dev/null" 2>&1 | head -20
echo "--- es nodes ---"
kubectl --context "$CTX" -n "$NS" exec es-ha-0 -c es -- sh -c \
  "curl -s 'http://127.0.0.1:9200/_cat/nodes?v' 2>/dev/null" 2>&1 | head -8

echo "===== 9. flink jobs ====="
LEADER=$(kubectl --context "$CTX" -n "$NS" get cm car-monit-flink-cluster-config-map \
  -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
echo "leader_ip=$LEADER"
JPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$LEADER" '$6==ip {print $1}')
echo "leader_jm=$JPOD"
kubectl --context "$CTX" -n "$NS" exec "$JPOD" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | head -c 800; echo
