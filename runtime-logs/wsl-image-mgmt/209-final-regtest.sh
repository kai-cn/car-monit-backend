#!/usr/bin/env bash
# @description 最终验证：控制面节点按需拉取（kubelet 经本地 registry）+ 集群全部 Pod 状态 + 节点/宿主/registry 存储统计
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/209-final-regtest.sh
set -u
CTX=kind-cilium-lab
REG=car-monit-registry
k() { kubectl --context "$CTX" "$@"; }

echo "===== 1. non-running pods (exclude Completed) ====="
k get pods -A --no-headers 2>/dev/null | awk '$4!="Running" && $4!="Completed" {print $1, $2, $3, $4}'
echo "--- car-monit deployments ---"
k -n car-monit get deploy --no-headers 2>/dev/null | awk '{print $1, $2, $3}'
echo "--- lakehouse deployments & pdb ---"
k -n lakehouse get deploy,pdb --no-headers 2>/dev/null | awk '{print $1, $2, $3, $4}'

echo "===== 2. kubelet on-demand pull test on control-plane (alpine:3.20 removed from node) ====="
k -n default delete pod regtest-pull --ignore-not-found >/dev/null 2>&1 || true
# 确保控制面无 alpine（按 ID 删除所有 alpine refs）
for id in $(docker exec cilium-lab-control-plane crictl images 2>/dev/null | awk '$1 ~ /alpine/ {print $3}' | sort -u); do
  docker exec cilium-lab-control-plane crictl rmi "$id" >/dev/null 2>&1 || true
done
cat > /tmp/regtest-pod.yaml <<'EOF'
apiVersion: v1
kind: Pod
metadata:
  name: regtest-pull
  namespace: default
spec:
  restartPolicy: Never
  nodeSelector:
    kubernetes.io/hostname: cilium-lab-control-plane
  tolerations:
    - key: node-role.kubernetes.io/control-plane
      operator: Exists
      effect: NoSchedule
  containers:
    - name: sleep
      image: alpine:3.20
      imagePullPolicy: IfNotPresent
      command: ["sleep", "60"]
EOF
BEFORE=$(docker logs "$REG" 2>&1 | wc -l | tr -d ' ')
k apply -f /tmp/regtest-pod.yaml >/dev/null 2>&1
for i in $(seq 1 20); do
  ph=$(k -n default get pod regtest-pull -o jsonpath='{.status.phase}' 2>/dev/null)
  echo "[$i] phase=${ph:-?}"
  [ "$ph" = "Running" ] && break
  sleep 2
done
k -n default describe pod regtest-pull 2>&1 | grep -E 'Scheduled|Pulling|Pulled|Started|Failed' | tail -5
echo "--- registry requests ---"
docker logs "$REG" 2>&1 | tail -n +$((BEFORE+1)) | grep -oE 'http.request.uri="[^"]+"|http.request.host="[^"]+"|http.response.status=[0-9]+' | head -12
k -n default delete pod regtest-pull --ignore-not-found >/dev/null 2>&1 || true
# 清理控制面测试拉入的 alpine
for id in $(docker exec cilium-lab-control-plane crictl images 2>/dev/null | awk '$1 ~ /alpine/ {print $3}' | sort -u); do
  docker exec cilium-lab-control-plane crictl rmi "$id" >/dev/null 2>&1 || true
done

echo "===== 3. storage summary ====="
docker system df 2>/dev/null | head -5
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  sz=$(docker exec "$n" sh -c 'du -sh /var/lib/containerd 2>/dev/null' | awk '{print $1}')
  cnt=$(docker exec "$n" crictl images -q 2>/dev/null | sort -u | wc -l | tr -d ' ')
  echo "$n containerd=$sz images=$cnt"
done
echo "registry_catalog_repos=$(curl -s -m 5 http://127.0.0.1:5000/v2/_catalog | python3 -c 'import json,sys;print(len(json.load(sys.stdin).get("repositories",[])))')"
echo "registry_volume_size=$(docker exec "$REG" sh -c 'du -sh /var/lib/registry 2>/dev/null' | awk '{print $1}')"
echo "host_tagged_images=$(docker images --format '{{.Repository}}:{{.Tag}}' | wc -l)"
