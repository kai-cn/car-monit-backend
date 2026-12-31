#!/usr/bin/env bash
# @description 检查 Grafana 容器就绪/重启原因、资源限制与旧 Pod 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:36:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10k-diag-grafana2.sh
# @dependencies kps 已部署
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana -o wide --show-labels
echo
echo "== container statuses of newest pod =="
P=$(kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana --sort-by=.metadata.creationTimestamp -o name | tail -1 | cut -d/ -f2)
kubectl --context "$CTX" -n monitoring get pod "$P" -o jsonpath='{range .status.containerStatuses[*]}{.name}{" ready="}{.ready}{" restarts="}{.restartCount}{" lastState="}{.lastState}{"\n"}{end}'
echo
echo "== grafana logs (last 15) =="
kubectl --context "$CTX" -n monitoring logs "$P" -c grafana --tail=15 2>&1 | cut -c1-220
echo
echo "== old pods deletionTimestamp =="
kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana -o jsonpath='{range .items[*]}{.metadata.name}{" del="}{.metadata.deletionTimestamp}{" phase="}{.status.phase}{"\n"}{end}'
echo
echo "== events =="
kubectl --context "$CTX" -n monitoring get events --field-selector involvedObject.kind=Pod --sort-by=.lastTimestamp | grep -i grafana | tail -10
