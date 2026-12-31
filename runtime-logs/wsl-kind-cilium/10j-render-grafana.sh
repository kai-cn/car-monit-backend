#!/usr/bin/env bash
# @description 渲染 kps 模板检查 grafana env 是否生效及 grafana 子 chart 支持的 env 结构
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:32:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10j-render-grafana.sh
# @dependencies helm、/tmp/kube-prometheus-stack-97.2.0.tgz
set -u
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
CHART=/tmp/kube-prometheus-stack-97.2.0.tgz
helm template kps "$CHART" -n monitoring -f "$BASE/kps-values.yaml" > /tmp/kps-check.yaml
echo "== rendered env for grafana container =="
awk '/name: kps-grafana/,/^---/' /tmp/kps-check.yaml | grep -nE 'GF_|env:|name: GF|preinstall|ENABLE' | head -30
echo
echo "== subchart grafana values file (env section) =="
tar -xOf "$CHART" kube-prometheus-stack/charts/grafana/values.yaml 2>/dev/null | grep -nE '^env:|envValueFrom:|^  GF_|preinstall' | head -10
tar -xOf "$CHART" kube-prometheus-stack/charts/grafana/templates/_pod.tpl 2>/dev/null | grep -nE '\.Values\.env|envValueFrom' | head -10
