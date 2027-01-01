#!/usr/bin/env bash
# @description 检查迁移前 dump 文件（列表/大小/目录）与旧 PG 数据库状态（版本、schema、大小）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 15:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/78-inspect-dump.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. old pg18 containers & version ====="
kubectl --context "$CTX" -n "$NS" get pod car-monit-pg18-0 -o jsonpath='containers={.spec.containers[*].name}{"\n"}' 2>&1
PGCT=$(kubectl --context "$CTX" -n "$NS" get pod car-monit-pg18-0 -o jsonpath='{.spec.containers[0].name}' 2>/dev/null)
kubectl --context "$CTX" -n "$NS" exec "car-monit-pg18-0" -c "$PGCT" -- psql -U postgres -d traffic -At -c "select 'version='||version(); select 'db_size='||pg_size_pretty(pg_database_size('traffic')); select 'schema='||nspname from pg_namespace where nspname not like 'pg_%' and nspname<>'information_schema' order by nspname;" 2>&1

echo
echo "===== 2. old pg table counts per schema ====="
kubectl --context "$CTX" -n "$NS" exec "car-monit-pg18-0" -c "$PGCT" -- psql -U postgres -d traffic -At -c "select schemaname||' tables='||count(*) from pg_tables where schemaname in ('carmonit','jl_data01') group by schemaname;" 2>&1

echo
echo "===== 3. debug pod to inspect backup pvc ====="
kubectl --context "$CTX" -n "$NS" delete pod pg-dump-inspect --ignore-not-found --force --grace-period=0 >/dev/null 2>&1 || true
cat > /tmp/pg-dump-inspect.yaml <<'EOF'
apiVersion: v1
kind: Pod
metadata:
  name: pg-dump-inspect
  namespace: car-monit
  labels:
    app: pg-dump-inspect
spec:
  restartPolicy: Never
  automountServiceAccountToken: false
  containers:
    - name: inspect
      image: car-monit/pg-opt3:kind
      imagePullPolicy: IfNotPresent
      command: ["sleep", "180"]
      volumeMounts:
        - name: backup
          mountPath: /backup
  volumes:
    - name: backup
      persistentVolumeClaim:
        claimName: car-monit-pg-backup
EOF
kubectl --context "$CTX" apply -f /tmp/pg-dump-inspect.yaml >/dev/null 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/pg-dump-inspect --timeout=90s 2>&1

echo "--- files in /backup ---"
kubectl --context "$CTX" -n "$NS" exec pg-dump-inspect -- sh -c 'ls -lh /backup' 2>&1

DUMP=$(kubectl --context "$CTX" -n "$NS" exec pg-dump-inspect -- sh -c 'ls -1 /backup/traffic-preha.dump 2>/dev/null' | tr -d '\r')
if [ -n "$DUMP" ]; then
  echo "--- dump TOC summary (traffic-preha.dump) ---"
  kubectl --context "$CTX" -n "$NS" exec pg-dump-inspect -- sh -c "pg_restore -l /backup/traffic-preha.dump | grep -E ' SCHEMA | EXTENSION ' | head -20" 2>&1
  echo "table entries: $(kubectl --context "$CTX" -n "$NS" exec pg-dump-inspect -- sh -c "pg_restore -l /backup/traffic-preha.dump | grep -c ' TABLE ' " | tr -d '\r')"
  echo "schema entries:"
  kubectl --context "$CTX" -n "$NS" exec pg-dump-inspect -- sh -c "pg_restore -l /backup/traffic-preha.dump | grep ' SCHEMA ' " 2>&1
fi

echo "--- cleanup inspect pod ---"
kubectl --context "$CTX" -n "$NS" delete pod pg-dump-inspect --force --grace-period=0 2>&1
