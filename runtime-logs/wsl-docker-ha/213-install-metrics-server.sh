#!/usr/bin/env bash
# @description 安装 kind 集群 metrics-server v0.7.2（kubectl top 依赖）：
#              1) 若本机镜像 car-monit/metrics-server:0.7.2 不存在，则用 Go 源码（codeload.github.com + goproxy.cn 可用）
#                 编译静态二进制并装入本地 alpine:3.20 基础镜像（Docker Hub / registry.k8s.io CDN 在 WSL 内不可达）；
#              2) kind load 到 cilium-lab；3) apply 00-metrics-server.yaml；4) 等待 APIService Available 并验证 kubectl top。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/213-install-metrics-server.sh
# @dependencies WSL openEuler 24.03、Docker、kind(context kind-cilium-lab)、Go(>=1.22，仅首次构建镜像需要)、网络可达 codeload.github.com 与 goproxy.cn
set -euo pipefail

CTX=kind-cilium-lab
IMG=car-monit/metrics-server:0.7.2
MANIFEST=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s/00-metrics-server.yaml
MS_VERSION=v0.7.2

if ! docker image inspect "$IMG" >/dev/null 2>&1; then
  echo "[1/4] build $IMG (metrics-server $MS_VERSION static binary + alpine:3.20)"
  if ! docker image inspect alpine:3.20 >/dev/null 2>&1; then
    docker pull docker.1ms.run/library/alpine:3.20 >/dev/null
    docker tag docker.1ms.run/library/alpine:3.20 alpine:3.20
  fi
  BIN=/tmp/metrics-server-$MS_VERSION
  if [ ! -x "$BIN" ]; then
    rm -rf /tmp/ms-src /tmp/metrics-server-$MS_VERSION.tar.gz
    curl -fsSL --max-time 90 -o /tmp/metrics-server-$MS_VERSION.tar.gz \
      "https://codeload.github.com/kubernetes-sigs/metrics-server/tar.gz/refs/tags/$MS_VERSION"
    mkdir -p /tmp/ms-src
    tar -xzf /tmp/metrics-server-$MS_VERSION.tar.gz -C /tmp/ms-src --strip-components=1
    (
      cd /tmp/ms-src
      GOPROXY=https://goproxy.cn,direct GOSUMDB=off GOMAXPROCS=2 CGO_ENABLED=0 \
        go build -trimpath -ldflags '-s -w' -o "$BIN" ./cmd/metrics-server
    )
  fi
  TMPCTX=$(mktemp -d)
  cp "$BIN" "$TMPCTX/metrics-server"
  cat > "$TMPCTX/Dockerfile" <<'EOF'
FROM alpine:3.20
COPY metrics-server /metrics-server
USER 1000:1000
EXPOSE 10250
ENTRYPOINT ["/metrics-server"]
EOF
  docker build -t "$IMG" "$TMPCTX" >/dev/null
  rm -rf "$TMPCTX"
else
  echo "[1/4] image $IMG already exists"
fi

echo "[2/4] kind load $IMG"
kind load docker-image "$IMG" --name cilium-lab >/dev/null

echo "[3/4] apply metrics-server manifest"
kubectl --context "$CTX" apply -f "$MANIFEST"

echo "[4/4] wait metrics API available"
for i in $(seq 1 60); do
  cond=$(kubectl --context "$CTX" get apiservice v1beta1.metrics.k8s.io -o jsonpath='{.status.conditions[?(@.type=="Available")].status}' 2>/dev/null || true)
  ready=$(kubectl --context "$CTX" -n kube-system get deploy metrics-server -o jsonpath='{.status.readyReplicas}' 2>/dev/null || true)
  echo "[$((i*2-2))s] apiservice_available=${cond:-unknown} deploy_ready=${ready:-0}"
  if [ "$cond" = "True" ] && [ "${ready:-0}" = "1" ]; then break; fi
  sleep 2
done
kubectl --context "$CTX" -n kube-system get pods -l k8s-app=metrics-server -o wide
echo "--- kubectl top nodes ---"
kubectl --context "$CTX" top nodes
echo "--- kubectl top pods -n car-monit ---"
kubectl --context "$CTX" -n car-monit top pods | head -20
