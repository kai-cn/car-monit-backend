#!/usr/bin/env bash
# @description PG HA 第一步：备份旧库快照 → 安装 CNPG operator → 注入 Superuser Secret → 应用集群清单并等待就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/74-pg-ha.sh
# @dependencies 旧 car-monit-pg18 运行中、backup PVC 可用、外网可达 github/ghcr
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env

echo "== 1) fresh dump old pg -> backup PVC =="
kubectl --context "$CTX" -n car-monit delete job pg-dump-preha --ignore-not-found >/dev/null 2>&1 || true
cat > /tmp/pg-dump-preha.yaml <<'EOF'
apiVersion: batch/v1
kind: Job
metadata:
  name: pg-dump-preha
  namespace: car-monit
spec:
  backoffLimit: 0
  template:
    spec:
      restartPolicy: Never
      automountServiceAccountToken: false
      containers:
        - name: dump
          image: car-monit/pg-opt3:kind
          imagePullPolicy: IfNotPresent
          env:
            - name: PGPASSWORD
              valueFrom:
                secretKeyRef:
                  name: car-monit-pg-auth
                  key: POSTGRES_PASSWORD
          command: ["bash","-c","pg_dump -h car-monit-pg18 -p 5433 -U postgres -d traffic -Fc -f /backup/traffic-preha.dump && ls -lh /backup | tail -3"]
          volumeMounts:
            - name: backup
              mountPath: /backup
      volumes:
        - name: backup
          persistentVolumeClaim:
            claimName: car-monit-pg-backup
EOF
kubectl --context "$CTX" apply -f /tmp/pg-dump-preha.yaml >/dev/null
kubectl --context "$CTX" -n car-monit wait --for=condition=complete job/pg-dump-preha --timeout=600s
kubectl --context "$CTX" -n car-monit logs job/pg-dump-preha | tail -3

echo
echo "== 2) install CNPG operator v1.31.0 =="
if kubectl --context "$CTX" get deploy -n cnpg-system cnpg-controller-manager >/dev/null 2>&1; then
  echo "operator already installed"
else
  curl -sS -m 30 -L -o /tmp/cnpg.yaml https://raw.githubusercontent.com/cloudnative-pg/cloudnative-pg/release-1.31/releases/cnpg-1.31.0.yaml
  kubectl --context "$CTX" apply --server-side --force-conflicts -f /tmp/cnpg.yaml >/dev/null
fi
kubectl --context "$CTX" -n cnpg-system rollout status deployment/cnpg-controller-manager --timeout=420s

echo
echo "== 3) superuser secret =="
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
kubectl --context "$CTX" -n car-monit create secret generic car-monit-pg-ha-superuser \
  --from-literal=username=postgres --from-literal=password="$PGPW" \
  --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - >/dev/null
unset PGPW

echo
echo "== 4) label workers =="
kubectl --context "$CTX" label node cilium-lab-worker cilium-lab-worker2 car-monit-pg/ha-eligible=true --overwrite

echo
echo "== 5) apply CNPG cluster =="
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml"
echo "waiting cluster healthy (image pull + initdb, ~3-6min)..."
deadline=$((SECONDS+720))
while [ $SECONDS -lt $deadline ]; do
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null || echo "")
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "  phase=$phase ready_instances=$ready"
  if [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ]; then break; fi
  sleep 15
done
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide 2>/dev/null || true
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide
echo
echo "== pg-ha services =="
kubectl --context "$CTX" -n car-monit get svc | grep pg-ha
free -h | head -2
