#!/usr/bin/env bash
# @description 诊断 Loki StatefulSet 未就绪原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/11b-diag-loki.sh
# @dependencies 11-loki.sh 已执行
set -u
CTX=kind-cilium-lab
echo "== sts/pods =="
kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=loki -o wide
kubectl --context "$CTX" -n monitoring get sts,pvc
echo
echo "== events =="
kubectl --context "$CTX" -n monitoring describe pod loki-0 | sed -n '/Events:/,$p' | tail -20
echo
echo "== logs =="
kubectl --context "$CTX" -n monitoring logs loki-0 -c loki --tail=30 2>&1 | cut -c1-220
echo
echo "== rendered config snippet =="
kubectl --context "$CTX" -n monitoring get configmap loki -o jsonpath='{.data.config\.yaml}' 2>/dev/null | head -40 || kubectl --context "$CTX" -n monitoring get cm | grep -i loki
