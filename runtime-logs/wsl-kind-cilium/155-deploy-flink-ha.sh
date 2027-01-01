#!/usr/bin/env bash
# @description 部署 Flink HA 集群（JM 2 副本 + TM 1 副本）并停用旧嵌入式 flink-job，观察 HA 启动与 TM 注册
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/155-deploy-flink-ha.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "===== 0. memory & stop embedded flink-job ====="
free -h | head -2
kubectl --context "$CTX" -n "$NS" scale deploy car-monit-flink-job --replicas=0 2>&1
kubectl --context "$CTX" -n "$NS" apply -f "$BASE/k8s/40a-flink-ha.yaml" 2>&1 | tail -8

echo "===== 1. wait pods ====="
sleep 8
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'flink-jobmanager|flink-taskmanager'
sleep 12
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'flink-jobmanager|flink-taskmanager'

echo "===== 2. HA configmaps created by Flink ====="
kubectl --context "$CTX" -n "$NS" get cm | grep -iE 'flink|leader' || true

echo "===== 3. JM logs tail ====="
for p in $(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o jsonpath='{.items[*].metadata.name}'); do
  echo "--- $p"
  kubectl --context "$CTX" -n "$NS" logs "$p" --tail=25 2>&1 | grep -aE 'ERROR|Exception|leader|Leader|HA|Kubernetes|Started|Starting|REST|session' | tail -12
done
echo "===== 4. TM logs tail ====="
kubectl --context "$CTX" -n "$NS" logs deploy/flink-taskmanager --tail=25 2>&1 | grep -aE 'ERROR|Exception|Registered|TaskManager|jobmanager|Started|Starting|Offer' | tail -12
