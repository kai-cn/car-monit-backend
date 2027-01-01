#!/usr/bin/env bash
# @description 查看 helper 镜像配置（entrypoint/cmd）与现存 helper pod spec，决定替换方案
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75i-inspect-helper.sh
set -u
CTX=kind-cilium-lab
echo "== worker crictl inspecti helper =="
docker exec cilium-lab-worker crictl inspecti docker.io/kindest/local-path-helper:v20241212-8ac705d0 2>&1 | grep -A12 -E '"entrypoint"|"cmd"|"args"' | head -20
echo
echo "== helper pod spec if exists =="
P=$(kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null | awk '/helper/{print $1; exit}')
echo "pod=$P"
[ -n "${P:-}" ] && kubectl --context "$CTX" -n local-path-storage get pod "$P" -o json | python3 -c "import json,sys; d=json.load(sys.stdin); c=d['spec']['containers'][0]; print('cmd=',c.get('command'),'args=',c.get('args')); print('mounts=',c.get('volumeMounts'))" 2>/dev/null || true
echo
echo "== host alpine:3.20 =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E '^alpine' | head -3
