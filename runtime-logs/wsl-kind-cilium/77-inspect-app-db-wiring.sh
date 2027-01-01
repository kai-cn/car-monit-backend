#!/usr/bin/env bash
# @description 检查 car-monit 命名空间应用与数据库现状：旧 PG 是否仍在、后端数据源指向、备份/恢复资源
# @author Tencent Hunyuan Hy
# @date 2027-01-01 15:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/77-inspect-app-db-wiring.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. workloads ====="
kubectl --context "$CTX" -n "$NS" get deploy,sts,pod,svc,pvc 2>&1 | grep -vE '^$'

echo
echo "===== 2. jobs ====="
kubectl --context "$CTX" -n "$NS" get jobs 2>&1

echo
echo "===== 3. backend deployment env (DB related) ====="
dep=$(kubectl --context "$CTX" -n "$NS" get deploy -o name 2>/dev/null | grep -iE 'backend|api|ruoyi' | head -3)
for d in $dep; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" get "$d" -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}={.value}{"\n"}{end}' 2>&1 | grep -iE 'DB|DATASOURCE|JDBC|POSTGRES|PG' || true
  kubectl --context "$CTX" -n "$NS" get "$d" -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}{" (from "}{.valueFrom.secretKeyRef.name}{"/"}{.valueFrom.secretKeyRef.key}{")\n"}{end}' 2>&1 | grep -iE 'DB|DATASOURCE|JDBC|POSTGRES|PG' || true
done

echo
echo "===== 4. old pg18 legacy resources ====="
kubectl --context "$CTX" -n "$NS" get pod,svc,pvc 2>&1 | grep -iE 'pg18|pg-backup|NAME' || true

echo
echo "===== 5. backup pvc content ====="
kubectl --context "$CTX" -n "$NS" get pvc car-monit-pg-backup -o wide 2>&1
echo
echo "===== 6. namespaces & cnpg operator ====="
kubectl --context "$CTX" -n cnpg-system get pods 2>&1
