#!/usr/bin/env bash
# @description 将迁移前 dump（traffic-preha.dump）恢复到 CNPG 集群 car-monit-pg-ha-rw 的 traffic 库（--no-owner，以 postgres 连接）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 15:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/80-restore-dump-to-cnpg.sh
# @dependencies CNPG 集群健康、备份 PVC 有 traffic-preha.dump、secret car-monit-pg-ha-superuser 存在
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. clean previous restore job ====="
kubectl --context "$CTX" -n "$NS" delete job pg-restore-preha --ignore-not-found >/dev/null 2>&1 || true

echo "===== 2. create restore job ====="
cat > /tmp/pg-restore-preha.yaml <<'EOF'
apiVersion: batch/v1
kind: Job
metadata:
  name: pg-restore-preha
  namespace: car-monit
spec:
  backoffLimit: 0
  activeDeadlineSeconds: 1800
  template:
    spec:
      restartPolicy: Never
      automountServiceAccountToken: false
      containers:
        - name: restore
          image: car-monit/pg-opt3:kind
          imagePullPolicy: IfNotPresent
          env:
            - name: PGPASSWORD
              valueFrom:
                secretKeyRef:
                  name: car-monit-pg-ha-superuser
                  key: password
          command:
            - bash
            - -c
            - |
              set -uo pipefail
              ls -lh /backup/traffic-preha.dump
              pg_restore -h car-monit-pg-ha-rw -p 5432 -U postgres -d traffic \
                --no-owner --no-privileges -j 2 /backup/traffic-preha.dump \
                > /tmp/restore.out 2> /tmp/restore.err
              rc=$?
              echo "pg_restore_rc=$rc"
              echo "errors=$(grep -c 'ERROR:' /tmp/restore.err || true)"
              grep 'ERROR:' /tmp/restore.err | head -20 || true
              echo "restore_summary_tail:"
              tail -3 /tmp/restore.err || true
              # 非致命错误（如已存在对象）也视为失败，让 job 失败以便排查
              [ "$rc" -eq 0 ]
          volumeMounts:
            - name: backup
              mountPath: /backup
          resources:
            requests:
              cpu: "200m"
              memory: "256Mi"
            limits:
              cpu: "1000m"
              memory: "768Mi"
      volumes:
        - name: backup
          persistentVolumeClaim:
            claimName: car-monit-pg-backup
EOF
kubectl --context "$CTX" apply -f /tmp/pg-restore-preha.yaml 2>&1

echo "===== 3. wait job ====="
kubectl --context "$CTX" -n "$NS" wait --for=condition=complete job/pg-restore-preha --timeout=600s 2>&1 || true
kubectl --context "$CTX" -n "$NS" get job pg-restore-preha 2>&1
echo "--- job logs ---"
kubectl --context "$CTX" -n "$NS" logs job/pg-restore-preha --tail=40 2>&1

echo
echo "===== 4. post-restore DB summary ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -d traffic -At -c "
select 'schema_tables='||schemaname||':'||count(*) from pg_tables where schemaname in ('carmonit','jl_data01','ctl','public') group by schemaname order by 1;
select 'db_size='||pg_size_pretty(pg_database_size('traffic'));
" 2>&1
