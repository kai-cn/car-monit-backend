#!/usr/bin/env bash
# @description 查看 Kind 节点内 containerd 配置与 registry mirror 是否生效
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08c-inspect-containerd.sh
# @dependencies kind 集群运行中
set -u
echo "== containerd version & config (registry parts) =="
docker exec cilium-lab-worker containerd --version
docker exec cilium-lab-worker grep -nE 'version|registry|mirror|config_path|docker\.io|endpoint' /etc/containerd/config.toml | head -40
echo
echo "== certs.d =="
docker exec cilium-lab-worker ls -la /etc/containerd/certs.d 2>&1 | head
echo
echo "== node->mirror connectivity =="
docker exec cilium-lab-worker sh -c 'timeout 8 curl -sS -o /dev/null -w "docker.1ms.run=%{http_code}\n" -I https://docker.1ms.run/v2/ 2>&1; timeout 8 curl -sS -o /dev/null -w "registry-1.docker.io=%{http_code}\n" -I https://registry-1.docker.io/v2/ 2>&1' || true
