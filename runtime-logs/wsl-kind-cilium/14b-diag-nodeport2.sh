#!/usr/bin/env bash
# @description 查看 mirrored 网络下 WSL 内 30080 监听地址与各网卡 IP
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:14:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/14b-diag-nodeport2.sh
# @dependencies 无
set -u
echo "== ip -4 addr =="
ip -4 -brief addr
echo
echo "== tcp listen 30080 (hex 7580) =="
cat /proc/net/tcp /proc/net/tcp6 2>/dev/null | awk 'NR==1 || /:7580/'
