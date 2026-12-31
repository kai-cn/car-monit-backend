#!/usr/bin/env bash
# @description Kind/Cilium 实验前置：停 car-monit Java 服务、安装 kmod 并预加载 tc/BPF 模块、安装 kind 与 cilium CLI
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/02-prepare.sh
# @dependencies sudo、dnf、可访问 github 的网络
set -u

echo "== stop car-monit java services =="
sudo systemctl stop car-monit-api car-monit-backend
systemctl is-active car-monit-api car-monit-backend 2>&1 || true

echo
echo "== install kmod =="
if command -v modprobe >/dev/null 2>&1; then
  echo "modprobe already present: $(command -v modprobe)"
else
  sudo dnf install -y kmod || { echo "DNf install kmod FAILED"; exit 1; }
fi
echo "modprobe: $(command -v modprobe)"

echo
echo "== load tc/bpf modules required by Cilium =="
sudo modprobe sch_ingress
sudo modprobe cls_bpf
sudo modprobe act_bpf
for m in sch_ingress cls_bpf act_bpf; do
  if [ -e "/sys/module/$m" ]; then echo "$m: LOADED"; else echo "$m: NOT-LOADED"; fi
done
printf 'sch_ingress\ncls_bpf\nact_bpf\n' | sudo tee /etc/modules-load.d/cilium-kind.conf >/dev/null
cat /etc/modules-load.d/cilium-kind.conf

echo
echo "== install kind v0.27.0 =="
if [ -x /usr/local/bin/kind ]; then
  echo "kind already: $(/usr/local/bin/kind version)"
else
  curl -sSLo /tmp/kind https://kind.sigs.k8s.io/dl/v0.27.0/kind-linux-amd64 && chmod +x /tmp/kind
  sudo mv /tmp/kind /usr/local/bin/kind
  echo "kind: $(/usr/local/bin/kind version)"
fi

echo
echo "== install cilium CLI =="
if [ -x /usr/local/bin/cilium ]; then
  echo "cilium already: $(/usr/local/bin/cilium version --client 2>&1 | head -1)"
else
  CILIUM_CLI_VERSION=$(curl -s https://raw.githubusercontent.com/cilium/cilium-cli/main/stable.txt)
  echo "cilium-cli version: $CILIUM_CLI_VERSION"
  curl -sSL --fail -o /tmp/cilium.tar.gz "https://github.com/cilium/cilium-cli/releases/download/${CILIUM_CLI_VERSION}/cilium-linux-amd64.tar.gz"
  sudo tar -xzf /tmp/cilium.tar.gz -C /usr/local/bin cilium
  rm -f /tmp/cilium.tar.gz
  /usr/local/bin/cilium version --client 2>&1 | head -1
fi

echo
echo "== tools =="
kind version
kubectl version --client 2>&1 | head -2
helm version --short
