#!/usr/bin/env bash
# @description v2.1 二.5 入口层落地：安装 Gateway API CRD、Helm 升级 Cilium 启用 Gateway API、部署 cert-manager 与自签 CA、签发 *.car-monit.local 证书、创建 Gateway/HTTPRoute 并通过 30080/30443 NodePort 暴露与验证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:55:00
# @usage bash 172-entry-gateway-layer.sh
# @dependencies 外网访问 github.com/helm.cilium.io；helm、kubectl、curl、jq、python3、openssl；kubeconfig 含 kind-cilium-lab 上下文；同目录 k8s/61a/61b/61c 清单；kind 已映射 30080/30443
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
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
ENTRY_DIR=/srv/car-monit/kind/entry
mkdir -p "$ENTRY_DIR"
GATEWAY_API_VERSION="${GATEWAY_API_VERSION:-v1.7.1}"
CERT_MANAGER_VERSION="${CERT_MANAGER_VERSION:-v1.16.2}"

echo ">>> [1/8] 安装 Gateway API CRD（${GATEWAY_API_VERSION}）"
# NOTE: Cilium 1.20.6 要求 Gateway API 具备 tlsroutes.v1 / backendtlspolicies.v1 / referencegrants.v1；
# 旧版 v1.2.0 standard 不包含这些 v1 类型，operator 会报 "Required GatewayAPI resources are not found"，
# 因此升级到 v1.7.1。v1.7.1 的 standard-install.yaml 已包含上述全部 v1 CRD；
# NOTE: 不要叠加 experimental-install.yaml：v1.7 的 safe-upgrades ValidatingAdmissionPolicy 会拒绝在 standard 上覆盖 experimental。
GW_CRD_FILE="$ENTRY_DIR/gateway-api-${GATEWAY_API_VERSION}-standard-install.yaml"
if [ ! -s "$GW_CRD_FILE" ]; then
  curl -fsSL --retry 3 -o "$GW_CRD_FILE" \
    "https://github.com/kubernetes-sigs/gateway-api/releases/download/${GATEWAY_API_VERSION}/standard-install.yaml"
fi
"${KUBECTL[@]}" apply --server-side --force-conflicts -f "$GW_CRD_FILE" >/dev/null
"${KUBECTL[@]}" get crd gateways.gateway.networking.k8s.io >/dev/null
"${KUBECTL[@]}" get crd tlsroutes.gateway.networking.k8s.io backendtlspolicies.gateway.networking.k8s.io >/dev/null
for crd_name in referencegrants.gateway.networking.k8s.io tlsroutes.gateway.networking.k8s.io backendtlspolicies.gateway.networking.k8s.io; do
  if ! "${KUBECTL[@]}" get crd "$crd_name" -o jsonpath='{.spec.versions[*].name}' | grep -qw v1; then
    echo "ERROR: $crd_name 缺少 v1 版本，Cilium Gateway API 无法启动" >&2
    exit 1
  fi
done

echo ">>> [2/8] Helm 升级 Cilium 开启 gatewayAPI（复用现有 values）"
helm repo add cilium https://helm.cilium.io --force-update >/dev/null
helm repo update cilium >/dev/null
CHART=$("${KUBECTL[@]}" -n kube-system get deploy cilium-operator -o jsonpath='{.metadata.annotations.meta\.helm\.sh/chart}' 2>/dev/null || true)
INSTALLED_CHART=$(helm -n kube-system list --filter '^cilium$' -o json | jq -r '.[0].chart // empty')
CILIUM_CHART_VERSION="${CILIUM_CHART_VERSION:-${INSTALLED_CHART#cilium-}}"
echo "Cilium chart version: ${CILIUM_CHART_VERSION} (annotation=${CHART})"
helm upgrade cilium cilium/cilium \
  --namespace kube-system \
  --version "$CILIUM_CHART_VERSION" \
  --reuse-values \
  --set gatewayAPI.enabled=true \
  --set gatewayAPI.enableAlpn=true \
  --set gatewayAPI.enableAppProtocol=true
"${KUBECTL[@]}" -n kube-system rollout status ds/cilium --timeout=300s
"${KUBECTL[@]}" -n kube-system rollout status deploy/cilium-operator --timeout=300s
# NOTE: Helm 升级仅改动 cilium-config ConfigMap 时 DaemonSet Pod 模板可能不变，Kubernetes 不会自动滚动；
# 旧 cilium-agent 仍以 enable-gateway-api=false / enable-envoy-config=false 运行（config-drift-checker 报 mismatch），
# NodePort 30080 会出现 Connection reset，必须显式滚动重启 agent 加载新配置。
"${KUBECTL[@]}" -n kube-system rollout restart ds/cilium
"${KUBECTL[@]}" -n kube-system rollout status ds/cilium --timeout=300s
"${KUBECTL[@]}" -n kube-system get pods -l k8s-app=cilium -o wide
# 等待 GatewayClass 被 Cilium operator 接管并 Accepted
for i in $(seq 1 60); do
  if [ "$("${KUBECTL[@]}" get gatewayclass cilium -o jsonpath='{.status.conditions[?(@.type=="Accepted")].status}' 2>/dev/null || true)" = "True" ]; then
    break
  fi
  sleep 2
done
if [ "$("${KUBECTL[@]}" get gatewayclass cilium -o jsonpath='{.status.conditions[?(@.type=="Accepted")].status}' 2>/dev/null || true)" != "True" ]; then
  # NOTE: operator 的 gateway-api 初始化 job 若在 CRD 就绪前已失败不会自动重试，需滚动重启 operator 重新初始化
  echo "GatewayClass 未被接管，重启 cilium-operator 重新初始化 Gateway API"
  "${KUBECTL[@]}" -n kube-system rollout restart deploy/cilium-operator
  "${KUBECTL[@]}" -n kube-system rollout status deploy/cilium-operator --timeout=300s
  for i in $(seq 1 60); do
    if [ "$("${KUBECTL[@]}" get gatewayclass cilium -o jsonpath='{.status.conditions[?(@.type=="Accepted")].status}' 2>/dev/null || true)" = "True" ]; then
      break
    fi
    sleep 2
  done
fi
"${KUBECTL[@]}" get gatewayclass
if [ "$("${KUBECTL[@]}" get gatewayclass cilium -o jsonpath='{.status.conditions[?(@.type=="Accepted")].status}' 2>/dev/null || true)" != "True" ]; then
  echo "ERROR: GatewayClass cilium 未被 Accepted，请检查 cilium-operator 日志" >&2
  exit 1
fi

echo ">>> [3/8] 部署 cert-manager ${CERT_MANAGER_VERSION}"
CM_FILE="$ENTRY_DIR/cert-manager-${CERT_MANAGER_VERSION}.yaml"
if [ ! -s "$CM_FILE" ]; then
  curl -fsSL --retry 3 -o "$CM_FILE" \
    "https://github.com/cert-manager/cert-manager/releases/download/${CERT_MANAGER_VERSION}/cert-manager.yaml"
fi
"${KUBECTL[@]}" apply --server-side --force-conflicts -f "$CM_FILE" >/dev/null
"${KUBECTL[@]}" -n cert-manager wait --for=condition=available deployment \
  cert-manager cert-manager-cainjector cert-manager-webhook --timeout=300s
"${KUBECTL[@]}" -n cert-manager get pods -o wide
# NOTE: deployment available 只是容器就绪，cainjector 仍需把 CA 注入 webhook APIService；
# 过早 apply Issuer 会报 "x509: certificate signed by unknown authority"，先等待 caBundle 非空并重试 apply。
for i in $(seq 1 60); do
  CA_LEN=$("${KUBECTL[@]}" get validatingwebhookconfiguration cert-manager-webhook -o jsonpath='{.webhooks[0].clientConfig.caBundle}' 2>/dev/null | wc -c || echo 0)
  if [ "${CA_LEN:-0}" -gt 100 ]; then
    break
  fi
  sleep 2
done
sleep 5

echo ">>> [4/8] 创建自签 CA 与 ClusterIssuer"
ISSUER_APPLIED=0
for i in $(seq 1 10); do
  if "${KUBECTL[@]}" apply -f "$SCRIPT_DIR/k8s/61a-cert-manager-issuers.yaml"; then
    ISSUER_APPLIED=1
    break
  fi
  echo "cert-manager webhook 尚未就绪，5s 后重试 (${i}/10)..."
  sleep 5
done
if [ "$ISSUER_APPLIED" -ne 1 ]; then
  echo "ERROR: 无法应用 cert-manager Issuer/Certificate（webhook 持续不可用）" >&2
  exit 1
fi
"${KUBECTL[@]}" -n cert-manager wait --for=condition=ready certificate/car-monit-ca --timeout=180s
for issuer in selfsigned-bootstrap car-monit-ca-issuer; do
  for i in $(seq 1 60); do
    if [ "$("${KUBECTL[@]}" get clusterissuer "$issuer" -o jsonpath='{.status.conditions[?(@.type=="Ready")].status}' 2>/dev/null || true)" = "True" ]; then
      break
    fi
    sleep 2
  done
done
"${KUBECTL[@]}" get clusterissuer
for issuer in selfsigned-bootstrap car-monit-ca-issuer; do
  if [ "$("${KUBECTL[@]}" get clusterissuer "$issuer" -o jsonpath='{.status.conditions[?(@.type=="Ready")].status}' 2>/dev/null || true)" != "True" ]; then
    echo "ERROR: ClusterIssuer $issuer 未 Ready" >&2
    exit 1
  fi
done

echo ">>> [5/8] 验证自签证书签发（临时 Certificate，验证后清理）"
cat <<'EOF' | "${KUBECTL[@]}" apply -f -
apiVersion: cert-manager.io/v1
kind: Certificate
metadata:
  name: test-cert
  namespace: default
spec:
  secretName: test-cert-tls
  duration: 2160h
  renewBefore: 360h
  commonName: test.car-monit.local
  dnsNames:
    - test.car-monit.local
  issuerRef:
    name: car-monit-ca-issuer
    kind: ClusterIssuer
EOF
"${KUBECTL[@]}" -n default wait --for=condition=ready certificate/test-cert --timeout=120s
"${KUBECTL[@]}" -n default get certificate test-cert
"${KUBECTL[@]}" -n default get secret test-cert-tls -o jsonpath='{.data}' | jq 'keys'
"${KUBECTL[@]}" -n default delete certificate test-cert --ignore-not-found
"${KUBECTL[@]}" -n default delete secret test-cert-tls --ignore-not-found

echo ">>> [6/8] 创建业务入口证书、Gateway 与 HTTPRoute"
"${KUBECTL[@]}" apply -f "$SCRIPT_DIR/k8s/61b-gateway-cert.yaml"
"${KUBECTL[@]}" -n "$NS" wait --for=condition=ready certificate/car-monit-gateway-cert --timeout=180s
"${KUBECTL[@]}" -n "$NS" get certificate car-monit-gateway-cert
# NOTE: Kind 无云 LoadBalancer 控制器，若不配置 Cilium LB IPAM 池，Gateway 会停在 AddressNotAssigned/Programmed=False
"${KUBECTL[@]}" apply -f "$SCRIPT_DIR/k8s/61d-cilium-lb-pool.yaml"
"${KUBECTL[@]}" apply -f "$SCRIPT_DIR/k8s/61c-gateway-routes.yaml"
for i in $(seq 1 90); do
  GW_PROG=$("${KUBECTL[@]}" -n "$NS" get gateway car-monit-gateway -o jsonpath='{.status.conditions[?(@.type=="Programmed")].status}' 2>/dev/null || true)
  if [ "$GW_PROG" = "True" ]; then
    break
  fi
  sleep 2
done
"${KUBECTL[@]}" -n "$NS" get gateway,httproute

echo ">>> [7/8] 通过 NodePort 30080/30443 暴露 Gateway"
# NOTE: kind 将宿主机/wsl 30080/30443 映射到 control-plane 容器；monitoring/kps-grafana 占用了 30080，
# 先把未运行的 kps-grafana 挪到空闲 NodePort，避免与 Gateway 冲突。
GRAFANA_NP=$("${KUBECTL[@]}" -n monitoring get svc kps-grafana -o jsonpath='{.spec.ports[0].nodePort}' 2>/dev/null || true)
if [ "$GRAFANA_NP" = "30080" ]; then
  FREE_PORT=""
  for p in $(seq 30090 30150); do
    if ! "${KUBECTL[@]}" get svc -A -o json | jq -e --argjson p "$p" '.items[].spec.ports[]? | select(.nodePort == $p)' >/dev/null 2>&1; then
      FREE_PORT="$p"
      break
    fi
  done
  if [ -z "$FREE_PORT" ]; then
    echo "ERROR: 找不到空闲 NodePort 迁移 kps-grafana" >&2
    exit 1
  fi
  echo "将 monitoring/kps-grafana NodePort 30080 -> ${FREE_PORT} 释放给 Gateway"
  "${KUBECTL[@]}" -n monitoring patch svc kps-grafana --type=json \
    -p "[{\"op\":\"replace\",\"path\":\"/spec/ports/0/nodePort\",\"value\":${FREE_PORT}}]"
fi

GW_SVC=""
for i in $(seq 1 60); do
  GW_SVC=$("${KUBECTL[@]}" -n "$NS" get svc -l gateway.networking.k8s.io/gateway-name=car-monit-gateway -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
  if [ -n "$GW_SVC" ]; then
    break
  fi
  sleep 2
done
if [ -z "$GW_SVC" ]; then
  echo "ERROR: 未找到 Cilium 为 Gateway 创建的 Service" >&2
  exit 1
fi
echo "Gateway Service: $GW_SVC"
SVC_JSON=$("${KUBECTL[@]}" -n "$NS" get svc "$GW_SVC" -o json)
PATCH=$(printf '%s' "$SVC_JSON" | python3 -c '
import json, sys
svc = json.load(sys.stdin)
patch = []
if svc["spec"].get("type") == "ClusterIP":
    patch.append({"op": "replace", "path": "/spec/type", "value": "NodePort"})
for idx, p in enumerate(svc["spec"]["ports"]):
    if p["port"] == 80:
        target = 30080
    elif p["port"] == 443:
        target = 30443
    else:
        continue
    op = "replace" if p.get("nodePort") else "add"
    patch.append({"op": op, "path": f"/spec/ports/{idx}/nodePort", "value": target})
print(json.dumps(patch))
')
if [ "$PATCH" != "[]" ]; then
  "${KUBECTL[@]}" -n "$NS" patch svc "$GW_SVC" --type=json -p "$PATCH"
fi
sleep 3
"${KUBECTL[@]}" -n "$NS" get svc "$GW_SVC" -o jsonpath='{range .spec.ports[*]}{.name}{"\t"}{.port}{"->"}{.nodePort}{"\n"}{end}'

# 幂等写入 /etc/hosts，供 WSL 内按域名访问与证书校验
for host in car-monit.local api.car-monit.local backend.car-monit.local; do
  if ! grep -qE "[[:space:]]${host}([[:space:]]|\$)" /etc/hosts; then
    echo "127.0.0.1 ${host}" >> /etc/hosts
  fi
done

echo ">>> [8/8] 通过 Gateway 验证 HTTP/HTTPS 业务入口"
wait_http() {
  local url="$1" host="$2" out="$3"
  local code="000"
  for i in $(seq 1 30); do
    code=$(curl -sS -o "$out" -w '%{http_code}' -H "Host: ${host}" "$url" || true)
    if [ "$code" = "200" ]; then
      return 0
    fi
    sleep 2
  done
  echo "ERROR: ${url} Host=${host} 返回 ${code}" >&2
  return 1
}
wait_http "http://127.0.0.1:30080/" "car-monit.local" /tmp/gw_front.out
echo "HTTP front: $(head -c 80 /tmp/gw_front.out | tr '\n' ' ')"
wait_http "http://127.0.0.1:30080/healthz" "api.car-monit.local" /tmp/gw_api.out
echo "HTTP api healthz: $(head -c 160 /tmp/gw_api.out | tr '\n' ' ')"
wait_http "http://127.0.0.1:30080/captchaImage" "backend.car-monit.local" /tmp/gw_backend.out
echo "HTTP backend captcha: $(head -c 120 /tmp/gw_backend.out | tr '\n' ' ')"

# HTTPS：使用 CA 证书链校验（不再依赖 -k），同时验证 SNI/Host 与证书 SAN
"${KUBECTL[@]}" -n "$NS" get secret car-monit-gateway-tls -o jsonpath='{.data.ca\.crt}' | base64 -d > /tmp/car-monit-ca.crt
HTTPS_CODE=$(curl -sS -o /tmp/gw_https.out -w '%{http_code}' --cacert /tmp/car-monit-ca.crt \
  --resolve car-monit.local:30443:127.0.0.1 https://car-monit.local:30443/ || true)
echo "HTTPS front (CA verified): ${HTTPS_CODE}"
if [ "$HTTPS_CODE" != "200" ]; then
  echo "ERROR: HTTPS 经 30443 访问失败（code=${HTTPS_CODE}）" >&2
  exit 1
fi
echo ">>> 入口层就绪：http://localhost:30080 / https://localhost:30443（Host: *.car-monit.local）"
