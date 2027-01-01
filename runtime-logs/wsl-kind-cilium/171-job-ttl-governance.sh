#!/usr/bin/env bash
# @description v2.1 二.7 Job TTL 治理：清理 4 个无 TTL 的 Completed Job；给 PG/Redis 备份 CronJob 补 ttlSecondsAfterFinished 与历史保留上限；手动触发 Redis 备份 Job 验证 PVC 挂载与 RDB 产出
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:55:00
# @usage bash 171-job-ttl-governance.sh
# @dependencies kubectl；kubeconfig 含 kind-cilium-lab 上下文；k8s/65-pg-backup.yaml、k8s/22-redis-backup.yaml；集群内 redis Cluster 运行中
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CTX="${CTX:-kind-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit

echo ">>> [1/5] 清理 4 个无 TTL 的僵尸 Completed Job"
"${KUBECTL[@]}" -n "$NS" delete job \
  car-monit-pg-backup-29979510 \
  car-monit-pg-backup-manual \
  pg-dump-preha \
  pg-restore-preha --ignore-not-found

echo ">>> [2/5] 更新 CronJob 清单（PG 备份 TTL=86400，Redis 备份 TTL=3600，历史保留 3/1）"
"${KUBECTL[@]}" -n "$NS" apply -f "$SCRIPT_DIR/k8s/65-pg-backup.yaml"
"${KUBECTL[@]}" -n "$NS" apply -f "$SCRIPT_DIR/k8s/22-redis-backup.yaml"

echo ">>> [3/5] 校验 CronJob TTL / 保留上限"
"${KUBECTL[@]}" -n "$NS" get cronjob -o custom-columns='NAME:.metadata.name,SCHEDULE:.spec.schedule,TTL:.spec.jobTemplate.spec.ttlSecondsAfterFinished,SUCCESS_LIMIT:.spec.successfulJobsHistoryLimit,FAIL_LIMIT:.spec.failedJobsHistoryLimit,CONCURRENCY:.spec.concurrencyPolicy'
for cj in $("${KUBECTL[@]}" -n "$NS" get cronjob -o name); do
  TTL=$("${KUBECTL[@]}" -n "$NS" get "$cj" -o jsonpath='{.spec.jobTemplate.spec.ttlSecondsAfterFinished}')
  if [ -z "$TTL" ] || [ "$TTL" -lt 3600 ]; then
    echo "ERROR: $cj 的 ttlSecondsAfterFinished 未达到 >=3600（当前=$TTL）" >&2
    exit 1
  fi
done

echo ">>> [4/5] 手动触发 Redis 备份 Job 验证链路"
JOB="redis-backup-verify-$(date +%H%M%S)"
"${KUBECTL[@]}" -n "$NS" create job --from=cronjob/car-monit-redis-backup "$JOB"
# NOTE: 手册提示从 CronJob 手动创建的 Job 可能不继承 TTL，这里显式补 ttlSecondsAfterFinished 防止产生新的僵尸 Job
"${KUBECTL[@]}" -n "$NS" patch job "$JOB" --type=merge -p '{"spec":{"ttlSecondsAfterFinished":3600}}' >/dev/null
"${KUBECTL[@]}" -n "$NS" wait --for=condition=complete "job/$JOB" --timeout=240s
echo "--- Redis 备份 Job 日志"
"${KUBECTL[@]}" -n "$NS" logs "job/$JOB" --tail=50
echo "--- Redis 备份 Pod 挂载的 PVC"
MOUNTED=$("${KUBECTL[@]}" -n "$NS" get pods -l "job-name=$JOB" -o json | jq -r '.items[].spec.volumes[]? | select(.persistentVolumeClaim) | .persistentVolumeClaim.claimName')
echo "mounted PVC: $MOUNTED"
if ! echo "$MOUNTED" | grep -q '^redis-backup$'; then
  echo "ERROR: 备份 Pod 未挂载 redis-backup PVC" >&2
  exit 1
fi
LOG=$("${KUBECTL[@]}" -n "$NS" logs "job/$JOB")
if echo "$LOG" | grep -q 'WARN'; then
  echo "ERROR: Redis 备份日志包含 WARN，备份可能未完整产出" >&2
  exit 1
fi
if ! echo "$LOG" | grep -q 'cluster-master-'; then
  echo "ERROR: Redis 备份日志未出现 cluster-master-*.rdb，请检查备份脚本" >&2
  exit 1
fi
echo "OK: Redis 备份 Job=$JOB 成功，PVC redis-backup 已被引用且产出 RDB；TTL=3600 到期后自动清理"

echo ">>> [5/5] 当前 Job 列表（僵尸 Job 已清理，仅保留带 TTL 的验证 Job）"
"${KUBECTL[@]}" -n "$NS" get jobs -o custom-columns='NAME:.metadata.name,COMPLETIONS:.status.succeeded,TTL:.spec.ttlSecondsAfterFinished,AGE:.metadata.creationTimestamp'
echo ">>> Job TTL 治理完成"
