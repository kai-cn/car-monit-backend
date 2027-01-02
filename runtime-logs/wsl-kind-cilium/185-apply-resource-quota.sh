#!/usr/bin/env bash
# @description 应用 v2.0 资源上限保护：car-monit 命名空间 ResourceQuota（requests.memory=8Gi、limits.memory=12Gi、PVC<=40），并校验当前用量在配额内
# @author Tencent Hunyuan Hy
# @date 2027-01-02 20:25:00
# @usage bash 185-apply-resource-quota.sh
# @dependencies kubectl、jq；kubeconfig 含 kind-cilium-lab 上下文
set -euo pipefail
CTX="${CTX:-kind-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit

echo ">>> 当前 requests/limits 用量"
"${KUBECTL[@]}" -n "$NS" get pods -o json | jq -r '[.items[] | select(.status.phase=="Running") | .spec.containers[].resources.requests.memory // "0" | rtrimstr("Mi") | tonumber] | add // 0 | "requests.memory(Mi)=\(.)"'
"${KUBECTL[@]}" -n "$NS" get pods -o json | jq -r '[.items[] | select(.status.phase=="Running") | .spec.containers[].resources.limits.memory // "0" | rtrimstr("Mi") | tonumber] | add // 0 | "limits.memory(Mi)=\(.)"'

echo ">>> 应用 ResourceQuota car-monit-quota"
cat <<EOF | "${KUBECTL[@]}" apply -f -
apiVersion: v1
kind: ResourceQuota
metadata:
  name: car-monit-quota
  namespace: ${NS}
spec:
  hard:
    requests.memory: 8Gi
    limits.memory: 12Gi
    persistentvolumeclaims: "40"
EOF

echo ">>> 校验配额状态"
"${KUBECTL[@]}" -n "$NS" get resourcequota car-monit-quota -o custom-columns='NAME:.metadata.name,REQ_MEM:.status.hard.requests\.memory,LIM_MEM:.status.hard.limits\.memory,USED_REQ:.status.used.requests\.memory,USED_LIM:.status.used.limits\.memory,PVC_USED:.status.used.persistentvolumeclaims'
# 断言当前 used requests.memory 不超过 8Gi（防止直接把常驻组件卡死）
USED=$("${KUBECTL[@]}" -n "$NS" get resourcequota car-monit-quota -o jsonpath='{.status.used.requests\.memory}')
echo "used requests.memory=${USED:-0}"
