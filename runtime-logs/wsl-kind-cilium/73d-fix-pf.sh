#!/usr/bin/env bash
# @description 修正端口转发服务：以 dev 用户运行并指定 KUBECONFIG，重启后从 Windows 验证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/73d-fix-pf.sh
set -euo pipefail
sudo tee /etc/systemd/system/car-monit-pf.service >/dev/null <<'EOF'
[Unit]
Description=car-monit persistent port-forwards (front/pg/api/backend)
After=network-online.target docker.service

[Service]
Type=simple
User=dev
Group=dev
Environment=HOME=/home/dev
Environment=KUBECONFIG=/home/dev/.kube/config
ExecStart=/usr/local/sbin/car-monit-pf.sh
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
EOF
sudo systemctl daemon-reload
sudo systemctl restart car-monit-pf.service
sleep 8
sudo systemctl is-active car-monit-pf.service
echo "== pf processes =="
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | awk '{print $NF}' | head -6
echo "== listeners (proc/net/tcp hex) =="
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
