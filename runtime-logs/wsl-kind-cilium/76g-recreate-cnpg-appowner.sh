#!/usr/bin/env bash
# @description 按修正后的清单重建 CNPG 集群：先注入真实 superuser 密码，删除旧集群/PVC，再 apply（owner=app），等待 2 实例健康
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76g-recreate-cnpg-appowner.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env

PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
if [ -z "$PGPW" ]; then
  echo "ERROR: password not found in $ENV_FILE"
  exit 1
fi

echo "===== 1. inject real superuser secret (password not printed) ====="
kubectl --context "$CTX" -n "$NS" create secret generic "$CL-superuser" \
  --from-literal=username=postgres --from-literal=password="$PGPW" \
  --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - 2>&1
unset PGPW

echo "===== 2. delete old cluster / pods / pvc ====="
kubectl --context "$CTX" -n "$NS" delete cluster "$CL" --wait=false 2>&1
sleep 4
kubectl --context "$CTX" -n "$NS" delete pods -l "cnpg.io/cluster=$CL" --force --grace-period=0 --ignore-not-found 2>&1
kubectl --context "$CTX" -n "$NS" delete pvc -l "cnpg.io/cluster=$CL" --force --grace-period=0 --ignore-not-found 2>&1
kubectl --context "$CTX" -n "$NS" delete pvc "$CL-1" "$CL-2" --force --grace-period=0 --ignore-not-found 2>&1
sleep 4
echo "remaining pods/pvc:"
kubectl --context "$CTX" -n "$NS" get pods,pvc 2>&1 | grep -E 'pg-ha|NAME' || echo "(none)"

echo "===== 3. apply cluster ====="
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml" 2>&1

echo "===== 4. poll healthy (up to 5min) ====="
for i in $(seq 1 30); do
  phase=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.phase}' 2>/dev/null)
  inst=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.instances}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] phase=$phase instances=$inst ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ] && break
  sleep 10
done

echo "===== 5. final state ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pvc 2>&1 | grep -E 'NAME|pg-ha'
