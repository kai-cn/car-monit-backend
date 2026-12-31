#!/usr/bin/env bash
# @description 诊断 registry.k8s.io / ghcr.io 在本机 WSL 与节点内的 DNS/网络可达性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10d-diag-pull.sh
# @dependencies 无
set -u
echo "== resolv.conf =="
cat /etc/resolv.conf
echo
echo "== getent =="
for h in registry.k8s.io ghcr.io quay.io registry-1.docker.io; do
  echo -n "$h => "; getent ahostsv4 "$h" | head -2 | tr '\n' ' '; echo
done
echo
echo "== curl =="
for u in https://registry.k8s.io/v2/ https://ghcr.io/v2/ https://quay.io/v2/; do
  echo -n "$u => "; curl -sS -m 10 -o /dev/null -w '%{http_code}\n' -I "$u" 2>&1 | tail -1
done
echo
echo "== docker pull error detail =="
docker pull registry.k8s.io/kube-state-metrics/kube-state-metrics:v2.21.0 2>&1 | tail -4
echo
echo "== node pull test for registry.k8s.io =="
docker exec cilium-lab-worker sh -c "timeout 30 ctr -n k8s.io images pull registry.k8s.io/kube-state-metrics/kube-state-metrics:v2.21.0 2>&1 | tail -4" || true
