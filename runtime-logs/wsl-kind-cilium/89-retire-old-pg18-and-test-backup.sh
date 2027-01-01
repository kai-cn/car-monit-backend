#!/usr/bin/env bash
# @description 下线旧 PG18 StatefulSet（缩 0 保留 PVC 回滚）并验证更新后的备份 CronJob 能对 CNPG -rw 服务产出新 dump
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/89-retire-old-pg18-and-test-backup.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. scale old pg18 statefulset to 0 (keep PVC for rollback) ====="
kubectl --context "$CTX" -n "$NS" scale statefulset car-monit-pg18 --replicas=0 2>&1
sleep 6
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -E 'NAME|pg18' || echo "pg18 pod gone"

echo "===== 2. run backup job from updated CronJob ====="
kubectl --context "$CTX" -n "$NS" delete job car-monit-pg-backup-ha-test --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" -n "$NS" create job --from=cronjob/car-monit-pg-backup car-monit-pg-backup-ha-test 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=complete job/car-monit-pg-backup-ha-test --timeout=300s 2>&1 || true
kubectl --context "$CTX" -n "$NS" get job car-monit-pg-backup-ha-test 2>&1
echo "--- backup job logs ---"
kubectl --context "$CTX" -n "$NS" logs job/car-monit-pg-backup-ha-test --tail=15 2>&1

echo "===== 3. cleanup test job ====="
kubectl --context "$CTX" -n "$NS" delete job car-monit-pg-backup-ha-test --ignore-not-found 2>&1

echo "===== 4. memory after retiring pg18 ====="
free -h | head -2
echo "===== 5. final pod list ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1
