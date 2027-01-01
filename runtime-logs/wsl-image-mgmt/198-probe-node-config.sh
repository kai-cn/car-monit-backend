#!/usr/bin/env bash
# @description 查看 kind 节点 containerd 配置与内置快照器/镜像加速插件支持，用于评估本地 registry 与懒加载（eStargz/Nydus）方案
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:30:00
set -u
docker exec cilium-lab-worker sh -c '
  echo "--- stargz/nydus binaries ---"
  ls /usr/local/bin /usr/bin /opt 2>/dev/null | grep -iE "stargz|nydus" || echo none
  echo "--- snapshotters ---"
  ctr -n k8s.io snapshotters ls 2>/dev/null | head -10
  echo "--- containerd config registry/mirror/snapshotter ---"
  grep -nE "registry|mirror|snapshotter|conf" /etc/containerd/config.toml 2>/dev/null | head -30
  echo "--- certs.d ---"
  ls -R /etc/containerd/certs.d 2>/dev/null | head -20
  echo "--- resolv/network ---"
  ip route 2>/dev/null | head -3
'
echo "--- registry container networks ---"
docker inspect car-monit-registry --format '{{json .NetworkSettings.Networks}}' 2>/dev/null | head -c 500; echo
echo "--- kind network gateway ---"
docker network inspect kind --format '{{(index .IPAM.Config 0).Gateway}}' 2>/dev/null
