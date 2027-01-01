#!/usr/bin/env bash
# @description 查看各节点污点与每个节点上的 Pod 镜像清单（用于按节点计算镜像保留集）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:35:00
set -u
CTX=kind-cilium-lab
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "=== $n ==="
  kubectl --context "$CTX" get node "$n" -o jsonpath='taints={.spec.taints}{"\n"}' 2>/dev/null
  echo "pods:"
  kubectl --context "$CTX" get pods -A --field-selector "spec.nodeName=$n" -o custom-columns=NS:.metadata.namespace,NAME:.metadata.name,IMAGES:.spec.containers[*].image,INIT:.spec.initContainers[*].image --no-headers 2>/dev/null
done
echo "=== workloads (deploy/sts/ds/job/cronjob) images ==="
kubectl --context "$CTX" get deploy,sts,ds,job,cronjob -A -o json 2>/dev/null | python3 -c "
import json,sys
d=json.load(sys.stdin)
imgs=set()
for it in d.get('items',[]):
    spec=it.get('spec') or {}
    tpl=(spec.get('template') or {}).get('spec') or {}
    for c in (tpl.get('containers') or []) + (tpl.get('initContainers') or []):
        imgs.add(c.get('image'))
for i in sorted(imgs): print(i)
"
