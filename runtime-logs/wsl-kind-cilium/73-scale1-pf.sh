#!/usr/bin/env bash
# @description 第一步：CNCF 组件缩容到 0（记录原始副本）、api/backend/front 缩到 1 副本、安装持久化端口转发 systemd 服务
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/73-scale1-pf.sh
set -u
CTX=kind-cilium-lab
REC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cncf-replicas.before-ha

echo "== record & scale CNCF to 0 =="
: > "$REC"
for ns in argocd kyverno monitoring keda; do
  for d in $(kubectl --context "$CTX" -n "$ns" get deploy -o name 2>/dev/null); do
    cur=$(kubectl --context "$CTX" -n "$ns" get "$d" -o jsonpath='{.spec.replicas}')
    echo "$ns|$d|$cur" >> "$REC"
    kubectl --context "$CTX" -n "$ns" scale "$d" --replicas=0 >/dev/null 2>&1 || true
  done
  for s in $(kubectl --context "$CTX" -n "$ns" get sts -o name 2>/dev/null); do
    cur=$(kubectl --context "$CTX" -n "$ns" get "$s" -o jsonpath='{.spec.replicas}')
    echo "$ns|$s|$cur" >> "$REC"
    kubectl --context "$CTX" -n "$ns" scale "$s" --replicas=0 >/dev/null 2>&1 || true
  done
done
kubectl --context "$CTX" -n monitoring patch ds/otel-collector-opentelemetry-collector-agent --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":{"car-monit-ha-disabled":"true"}}}}}' >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring patch ds/kps-prometheus-node-exporter --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":{"car-monit-ha-disabled":"true"}}}}}' >/dev/null 2>&1 || true
echo "recorded:"; cat "$REC"

echo
echo "== car-monit scale to 1 =="
for d in car-monit-api car-monit-backend car-monit-front; do
  kubectl --context "$CTX" -n car-monit scale deployment/$d --replicas=1
done

echo
echo "== install persistent port-forward service =="
sudo tee /usr/local/sbin/car-monit-pf.sh >/dev/null <<'EOF'
#!/usr/bin/env bash
# car-monit 端口转发（进程退出自动由 systemd 重启）
set -u
CTX=kind-cilium-lab
for i in $(seq 1 60); do kubectl --context "$CTX" version >/dev/null 2>&1 && break; sleep 5; done
while true; do
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/dev/null 2>&1 &
  P1=$!
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-pg18 15432:5433 >/dev/null 2>&1 &
  P2=$!
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/dev/null 2>&1 &
  P3=$!
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/dev/null 2>&1 &
  P4=$!
  wait -n; sleep 3
  for p in $P1 $P2 $P3 $P4; do kill "$p" 2>/dev/null; done
  sleep 2
done
EOF
sudo chmod +x /usr/local/sbin/car-monit-pf.sh
sudo tee /etc/systemd/system/car-monit-pf.service >/dev/null <<'EOF'
[Unit]
Description=car-monit persistent port-forwards (front/pg/api/backend)
After=network-online.target docker.service

[Service]
Type=simple
ExecStart=/usr/local/sbin/car-monit-pf.sh
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
EOF
sudo systemctl daemon-reload
sudo systemctl enable --now car-monit-pf.service 2>&1 | head -2
sleep 6
sudo systemctl is-active car-monit-pf.service

echo
echo "== free memory & cpu =="
sleep 20
free -h
