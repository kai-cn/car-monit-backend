#!/usr/bin/env bash
# @description 诊断 Windows 访问 Grafana NodePort 30080 超时的原因（监听地址/防火墙/mirrored 网络）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/14-diag-nodeport.sh
# @dependencies kind 集群运行中
set -u
echo "== WSL listeners on 30080 =="
ss -ltnp 2>/dev/null | grep 30080 || echo "none in ss"
echo
echo "== iptables docker 30080 =="
sudo iptables -t nat -S 2>/dev/null | grep 30080 || echo "none in iptables"
echo
echo "== WSL ip =="
hostname -I
echo
echo "== curl from WSL to WSL IP:30080 =="
IP=$(hostname -I | awk '{print $1}')
curl -sS -m 8 -o /dev/null -w "wsl-ip($IP):30080 => HTTP %{http_code}\n" "http://$IP:30080/login" || true
echo
echo "== curl to kind node IP:30080 =="
for ip in 172.19.0.2 172.19.0.3 172.19.0.4; do
  curl -sS -m 5 -o /dev/null -w "$ip:30080 => HTTP %{http_code}\n" "http://$ip:30080/login" || true
done
echo
echo "== docker port cilium-lab-control-plane =="
docker port cilium-lab-control-plane 2>/dev/null || true
