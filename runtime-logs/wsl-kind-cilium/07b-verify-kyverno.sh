#!/usr/bin/env bash
# @description 应用 Kyverno 1.20 ValidatingPolicy 示例并验证策略就绪与控制器状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/07b-verify-kyverno.sh
# @dependencies Kyverno 已安装、disallow-latest-tag.yaml 存在
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
kubectl --context "$CTX" apply -f "$BASE/disallow-latest-tag.yaml"
sleep 8
echo "== validatingpolicy =="
kubectl --context "$CTX" get validatingpolicy disallow-latest-tag
kubectl --context "$CTX" get validatingpolicy disallow-latest-tag -o jsonpath='{.status.conditions[*].type}{" "}{.status.conditions[*].status}{"\n"}'
echo
echo "== server dry-run pod with latest tag (expect allowed under Audit) =="
kubectl --context "$CTX" run latest-test --image=nginx:latest --dry-run=server -o name 2>&1 || true
echo
echo "== kyverno pods =="
kubectl --context "$CTX" -n kyverno get pods -o wide
echo
free -h
