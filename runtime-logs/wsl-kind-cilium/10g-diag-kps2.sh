#!/usr/bin/env bash
# @description 诊断 kps 安装后 Grafana 未就绪及其他组件状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:12:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10g-diag-kps2.sh
# @dependencies kps 已安装
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n monitoring get pods -o wide
echo
echo "== events =="
kubectl --context "$CTX" -n monitoring get events --sort-by=.lastTimestamp | tail -15
echo
echo "== grafana describe =="
kubectl --context "$CTX" -n monitoring describe deploy kps-grafana | grep -A10 'Conditions:' | head -14
P=$(kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana -o name | head -1 | cut -d/ -f2)
[ -n "$P" ] && kubectl --context "$CTX" -n monitoring describe pod "$P" | sed -n '/Events:/,$p' | tail -15
[ -n "$P" ] && kubectl --context "$CTX" -n monitoring logs "$P" --tail=20 2>&1 | tail -20
echo
free -h
