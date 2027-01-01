#!/usr/bin/env bash
# @description 将本地 registry（car-monit-registry:5000）接入 kind 网络并为各镜像仓库生成 containerd hosts.toml 镜像源（本地 registry 优先），
#              然后用测试镜像验证 kind 节点可经本地 registry 拉取（docker.io 与 ghcr.io 两种 registry 路径）。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/201-setup-kind-registry.sh
# @dependencies WSL Docker、kind 集群 cilium-lab、registry 容器 car-monit-registry、镜像 alpine:3.20 与 ghcr.io/jkroepke/kube-webhook-certgen:1.11.4
# 注意：/srv/car-monit/kind/certs.d 在 WSL 中由 root 拥有，写入需 sudo
set -u
REG=car-monit-registry
CERTS_SRC=/srv/car-monit/kind/certs.d
TS=$(date +%Y%m%d%H%M%S)

echo "===== 1. ensure registry container & kind network ====="
docker ps --format '{{.Names}}' | grep -qx "$REG" || { echo "registry container missing"; exit 1; }
if ! docker inspect "$REG" --format '{{json .NetworkSettings.Networks}}' | grep -q '"kind"'; then
  docker network connect kind "$REG" && echo "connected $REG -> kind"
else
  echo "$REG already on kind network"
fi
REG_IP=$(docker inspect "$REG" --format '{{(index .NetworkSettings.Networks "kind").IPAddress}}')
echo "registry_kind_ip=$REG_IP"

echo "===== 2. test node -> registry reachability (name & ip) ====="
for ep in "$REG:5000" "$REG_IP:5000"; do
  if docker exec cilium-lab-worker bash -c "exec 3<>/dev/tcp/${ep%:*}/${ep#*:}" 2>/dev/null; then
    echo "TCP $ep ok"
  else
    echo "TCP $ep FAILED"
  fi
done

echo "===== 3. write certs.d hosts.toml with local registry mirror first ====="
sudo mkdir -p "$CERTS_SRC"
if [ ! -d "$CERTS_SRC.bak.$TS" ]; then
  sudo cp -a "$CERTS_SRC" "$CERTS_SRC.bak.$TS"
fi
gen_local() {
  local hostdir=$1 server=$2
  sudo mkdir -p "$CERTS_SRC/$hostdir"
  printf '%s\n' \
    "# @description kind 节点 containerd $hostdir 拉取配置：本地 registry 优先（按需拉取），失败回退 $server 或国内加速源" \
    "# @author Tencent Hunyuan Hy" \
    "# @date 2027-01-01 20:10:00" \
    "# @usage 由 201-setup-kind-registry.sh 生成到 /srv/car-monit/kind/certs.d/$hostdir/hosts.toml，kind 节点挂载为 /etc/containerd/certs.d/$hostdir/hosts.toml" \
    "server = \"$server\"" \
    "" \
    "[host.\"http://$REG:5000\"]" \
    "  capabilities = [\"pull\", \"resolve\"]" \
    | sudo tee "$CERTS_SRC/$hostdir/hosts.toml" >/dev/null
  # 本地 registry 写为 pull/resolve 源；http 端点无需 TLS
  sudo chmod 644 "$CERTS_SRC/$hostdir/hosts.toml"
}
gen_local docker.io https://registry-1.docker.io
sudo tee -a "$CERTS_SRC/docker.io/hosts.toml" >/dev/null <<'EOF'

[host."https://docker.1ms.run"]
  capabilities = ["pull", "resolve"]
[host."https://docker.m.daocloud.io"]
  capabilities = ["pull", "resolve"]
EOF
gen_local quay.io https://quay.io
gen_local ghcr.io https://ghcr.io
gen_local registry.k8s.io https://registry.k8s.io
gen_local reg.kyverno.io https://reg.kyverno.io
gen_local public.ecr.aws https://public.ecr.aws
gen_local k8s.m.daocloud.io https://k8s.m.daocloud.io
gen_local docker.1ms.run https://docker.1ms.run
sudo find "$CERTS_SRC" -maxdepth 2 -name hosts.toml | sort

echo "===== 4. push test images to local registry ====="
docker tag alpine:3.20 localhost:5000/library/alpine:3.20
docker push localhost:5000/library/alpine:3.20 2>&1 | tail -1
docker tag ghcr.io/jkroepke/kube-webhook-certgen:1.11.4 localhost:5000/jkroepke/kube-webhook-certgen:1.11.4
docker push localhost:5000/jkroepke/kube-webhook-certgen:1.11.4 2>&1 | tail -1
echo "--- registry catalog ---"
curl -s -m 5 http://127.0.0.1:5000/v2/_catalog | head -c 600; echo

echo "===== 5. verify kind node pulls via local registry ====="
rmi_ref_on_node() { # $1 node, $2 repo, $3 tag
  local id
  id=$(docker exec "$1" crictl images 2>/dev/null | awk -v r="$2" -v t="$3" '$1==r && $2==t {print $3}' | head -1)
  if [ -n "$id" ]; then docker exec "$1" crictl rmi "$id" 2>&1 | tail -1; else echo "(not present: $2:$3 on $1)"; fi
}
rmi_ref_on_node cilium-lab-worker docker.io/library/alpine 3.20
rmi_ref_on_node cilium-lab-worker ghcr.io/jkroepke/kube-webhook-certgen 1.11.4
BEFORE=$(docker logs "$REG" 2>&1 | wc -l | tr -d ' ')
echo "--- crictl pull alpine:3.20 ---"
docker exec cilium-lab-worker crictl pull alpine:3.20 2>&1 | tail -3
echo "--- crictl pull ghcr.io/jkroepke/kube-webhook-certgen:1.11.4 ---"
docker exec cilium-lab-worker crictl pull ghcr.io/jkroepke/kube-webhook-certgen:1.11.4 2>&1 | tail -3
echo "--- registry log lines during pull ---"
docker logs "$REG" 2>&1 | tail -n +$((BEFORE+1)) | tail -16
