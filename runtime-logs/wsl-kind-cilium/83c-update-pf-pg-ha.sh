#!/usr/bin/env bash
# @description 将持久化端口转发的 15432 目标从旧 pg18 切换为 CNPG 高可用 -rw 服务，重启服务并检查监听
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/83c-update-pf-pg-ha.sh
set -euo pipefail

sudo tee /usr/local/sbin/car-monit-pf.sh >/dev/null <<'EOF'
#!/usr/bin/env bash
# car-monit 端口转发（进程退出自动由 systemd 重启）
set -u
CTX=kind-cilium-lab
for i in $(seq 1 60); do kubectl --context "$CTX" version >/dev/null 2>&1 && break; sleep 5; done
while true; do
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/dev/null 2>&1 &
  P1=$!
  kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-pg-ha-rw 15432:5432 >/dev/null 2>&1 &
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
sudo systemctl restart car-monit-pf.service
sleep 8
echo "service=$(systemctl is-active car-monit-pf.service)"
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | awk '{for(i=1;i<=NF;i++) if($i=="port-forward") print $(i+3), $(i+4)}'
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
