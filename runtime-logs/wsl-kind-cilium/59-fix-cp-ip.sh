#!/usr/bin/env bash
# @description 修复 WSL 重启后 kind 网桥 IP 漂移：把 control-plane 固定回 kubeadm 端点 172.19.0.4，并固化节点 IP/自启策略
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/59-fix-cp-ip.sh
set -euo pipefail
echo "== pin control-plane back to 172.19.0.4 =="
docker network disconnect kind cilium-lab-control-plane || true
docker network connect --ip 172.19.0.4 kind cilium-lab-control-plane
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n ip="
  docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' "$n"
done
echo
echo "== ensure restart policy =="
docker update --restart unless-stopped cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2 >/dev/null
echo
echo "== install kind-node-ip pin systemd unit (oneshot, after docker) =="
cat > /tmp/kind-node-ips.sh <<'EOF'
#!/usr/bin/env bash
# 固定 kind 节点在 docker 网桥 kind 上的 IP，保证 kubeadm apiserver 端点 172.19.0.4:6443 不漂移
set -e
for i in $(seq 1 30); do docker info >/dev/null 2>&1 && break; sleep 2; done
declare -A WANT=( [cilium-lab-control-plane]=172.19.0.4 [cilium-lab-worker]=172.19.0.3 [cilium-lab-worker2]=172.19.0.2 )
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  docker inspect "$n" >/dev/null 2>&1 || continue
  docker inspect -f '{{.State.Running}}' "$n" | grep -q true || docker start "$n" >/dev/null
  cur=$(docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' "$n")
  want=${WANT[$n]}
  if [ "$cur" != "$want" ]; then
    docker network disconnect kind "$n" || true
    docker network connect --ip "$want" kind "$n"
  fi
done
EOF
chmod +x /tmp/kind-node-ips.sh
sudo mv /tmp/kind-node-ips.sh /usr/local/sbin/kind-node-ips.sh
sudo tee /etc/systemd/system/kind-node-ips.service >/dev/null <<'EOF'
[Unit]
Description=Pin kind node IPs on docker network
After=docker.service
Requires=docker.service

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/kind-node-ips.sh
RemainAfterExit=yes

[Install]
WantedBy=multi-user.target
EOF
sudo systemctl daemon-reload
sudo systemctl enable --now kind-node-ips.service 2>&1 | head -2
sudo systemctl status kind-node-ips.service --no-pager 2>&1 | head -5
