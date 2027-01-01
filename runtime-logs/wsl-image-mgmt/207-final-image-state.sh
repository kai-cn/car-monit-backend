#!/usr/bin/env bash
# @description 镜像治理收尾验证：宿主 Docker/各 kind 节点 containerd 占用、本地 registry 唯一镜像源、CNCF 组件单副本校验、
#              按需拉取实测（kubectl run 到无本地镜像的控制面节点）与集群 Pod 健康检查。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/207-final-image-state.sh
# @dependencies WSL Docker、kubectl(kind-cilium-lab)、本地 registry
set -u
CTX=kind-cilium-lab
REG=localhost:5000
NODES="cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2"

echo "===== 1. 存储占用 ====="
docker system df 2>/dev/null | head -5
for n in $NODES; do
  sz=$(docker exec "$n" sh -c 'du -sh /var/lib/containerd 2>/dev/null' | awk '{print $1}')
  cnt=$(docker exec "$n" crictl images -q 2>/dev/null | sort -u | wc -l | tr -d ' ')
  echo "$n containerd=$sz images=$cnt"
done
echo "registry_catalog_repos=$(curl -s -m 5 http://127.0.0.1:5000/v2/_catalog | python3 -c 'import json,sys;print(len(json.load(sys.stdin).get("repositories",[])))' 2>/dev/null)"
echo "registry_volume_size=$(docker exec car-monit-registry sh -c 'du -sh /var/lib/registry 2>/dev/null' | awk '{print $1}')"

echo "===== 2. CNCF 栈镜像：仅本地 registry 1 份 ====="
for repo in grafana/grafana argoproj/argocd kyverno/kyverno kedacore/keda dexidp/dex prometheus/prometheus; do
  tag=$(curl -s -m 5 "http://127.0.0.1:5000/v2/$repo/tags/list" | python3 -c 'import json,sys;print(",".join(json.load(sys.stdin).get("tags") or []))' 2>/dev/null)
  nodes_cnt=0
  for n in $NODES; do
    c=$(docker exec "$n" crictl images 2>/dev/null | awk -v r="$repo" 'index($1,r)>0' | wc -l | tr -d ' ')
    nodes_cnt=$((nodes_cnt + c))
  done
  host_cnt=$(docker images --format '{{.Repository}}:{{.Tag}}' | grep -c "/$repo:" || true)
  echo "  $repo registry_tags=[$tag] host_copy=$host_cnt node_copies=$nodes_cnt"
done
echo "--- digest 引用 cilium 组件保留（节点本地）---"
for repo in quay.io/cilium/cilium quay.io/cilium/cilium-envoy quay.io/cilium/operator-generic; do
  c=0
  for n in $NODES; do
    k=$(docker exec "$n" crictl images 2>/dev/null | awk -v r="$repo" 'index($1,r)>0' | wc -l | tr -d ' ')
    c=$((c+k))
  done
  echo "  $repo node_copies=$c"
done

echo "===== 3. 按需拉取实测：普通 Pod 调度到控制面（本地无 backend 镜像，拉本地 registry）====="
kubectl --context "$CTX" -n default delete pod regtest-pull --ignore-not-found >/dev/null 2>&1 || true
BEFORE=$(docker logs car-monit-registry 2>&1 | wc -l | tr -d ' ')
kubectl --context "$CTX" -n default run regtest-pull --image=car-monit/backend:jib-656be1f3 --restart=Never --command -- sleep 30 \
  --overrides='{"spec":{"nodeSelector":{"kubernetes.io/hostname":"cilium-lab-control-plane"},"tolerations":[{"key":"node-role.kubernetes.io/control-plane","operator":"Exists","effect":"NoSchedule"}]}}' >/dev/null 2>&1
for i in $(seq 1 30); do
  ph=$(kubectl --context "$CTX" -n default get pod regtest-pull -o jsonpath='{.status.phase}' 2>/dev/null)
  echo "[$i] regtest phase=${ph:-?}"
  [ "$ph" = "Running" ] && break
  sleep 1
done
echo "--- registry requests during pod pull ---"
docker logs car-monit-registry 2>&1 | tail -n +$((BEFORE+1)) | grep -oE 'http.request.uri="[^"]+"|http.response.status=[0-9]+' | head -8
kubectl --context "$CTX" -n default delete pod regtest-pull --ignore-not-found >/dev/null 2>&1 || true

echo "===== 4. 集群健康复核 ====="
kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | awk '$3!="Running" && $3!="Completed" {print "NOT_RUNNING", $1, $2, $3}' | head -10
echo "car-monit: $(kubectl --context "$CTX" -n car-monit get deploy --no-headers 2>/dev/null | awk '{printf "%s=%s/%s ", $1,$2,$3}')"
echo "lakehouse: $(kubectl --context "$CTX" -n lakehouse get deploy --no-headers 2>/dev/null | awk '{printf "%s=%s/%s ", $1,$2,$3}')"
AP=$(kubectl --context "$CTX" -n lakehouse get pods -l app=lakehouse-api --no-headers 2>/dev/null | awk '$3=="Running"{print $1}' | head -1)
[ -n "$AP" ] && kubectl --context "$CTX" -n lakehouse exec "$AP" -- python -c "import urllib.request as u; print('lakehouse_healthz=', u.urlopen('http://127.0.0.1:8080/healthz', timeout=5).status)" 2>/dev/null || true
docker images --format '{{.Repository}}:{{.Tag}}' | wc -l | xargs echo "host_docker_tagged_images="
