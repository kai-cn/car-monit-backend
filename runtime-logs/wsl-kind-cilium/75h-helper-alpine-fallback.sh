#!/usr/bin/env bash
# @description helper 镜像拉取受阻的回退：改用本地已有 alpine:3.20 作为 local-path helper 镜像并加载到全部节点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75h-helper-alpine-fallback.sh
set -u
CTX=kind-cilium-lab
echo "== current helperPod template =="
kubectl --context "$CTX" -n local-path-storage get cm local-path-config -o jsonpath='{.data.helperPod\.yaml}' | head -40
echo
echo "== ensure alpine:3.20 on host and all nodes =="
docker image inspect alpine:3.20 >/dev/null 2>&1 || docker pull alpine:3.20 >/dev/null 2>&1
kind load docker-image --name cilium-lab alpine:3.20 2>&1 | tail -2
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n alpine="; docker exec "$n" crictl images 2>/dev/null | grep -c 'alpine.*3.20'
done
echo "== patch helper image to alpine:3.20 (backup original) =="
kubectl --context "$CTX" -n local-path-storage get cm local-path-config -o jsonpath='{.data.yaml}' | cp /dev/stdin /tmp/localpath-orig.yaml 2>/dev/null || true
kubectl --context "$CTX" -n local-path-storage get cm local-path-config -o json > /tmp/localpath-cm.json
python3 - <<'PY'
import json
cm=json.load(open('/tmp/localpath-cm.json'))
hp=cm['data']['helperPod.yaml']
hp2=hp.replace('docker.io/kindest/local-path-helper:v20241212-8ac705d0','alpine:3.20')
cm['data']['helperPod.yaml']=hp2
json.dump(cm,open('/tmp/localpath-cm2.json','w'))
PY
kubectl --context "$CTX" -n local-path-storage replace -f /tmp/localpath-cm2.json >/dev/null
kubectl --context "$CTX" -n local-path-storage rollout restart deploy/local-path-provisioner >/dev/null
sleep 8
kubectl --context "$CTX" -n car-monit delete pvc car-monit-pg-ha-1 --ignore-not-found --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete pod -l cnpg.io/cluster=car-monit-pg-ha --force --grace-period=0 >/dev/null 2>&1 || true
sleep 5
kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null
kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
