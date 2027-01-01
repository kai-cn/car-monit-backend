#!/usr/bin/env bash
# @description 生成 Redis TLS 自签 CA/服务端证书与 Java truststore JKS，并写入 K8s Secret redis-tls / redis-tls-client（证书仅存 WSL /srv/car-monit/tls，不落仓库）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/152-gen-redis-tls.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
DIR=/srv/car-monit/redis-tls
mkdir -p "$DIR"
if [ ! -f "$DIR/redis.crt" ] || [ ! -f "$DIR/ca.crt" ] || [ ! -f "$DIR/truststore.jks" ]; then
  echo "generating TLS certs in $DIR"
  openssl genrsa -out "$DIR/ca.key" 2048 >/dev/null 2>&1
  openssl req -x509 -new -nodes -key "$DIR/ca.key" -sha256 -days 3650 -subj "/CN=car-monit-redis-ca" -out "$DIR/ca.crt" >/dev/null 2>&1
  cat > "$DIR/san.cnf" <<'EOF'
[req]
distinguished_name=req_distinguished_name
req_extensions=v3_req
prompt=no
[req_distinguished_name]
CN=redis-cluster
[v3_req]
subjectAltName=@alt_names
[alt_names]
DNS.1=redis-cluster-headless.car-monit.svc.cluster.local
DNS.2=*.redis-cluster-headless.car-monit.svc.cluster.local
DNS.3=redis-cluster-0.redis-cluster-headless.car-monit.svc.cluster.local
DNS.4=redis-cluster-1.redis-cluster-headless.car-monit.svc.cluster.local
DNS.5=redis-cluster-2.redis-cluster-headless.car-monit.svc.cluster.local
DNS.6=redis-cluster-3.redis-cluster-headless.car-monit.svc.cluster.local
DNS.7=redis-cluster-4.redis-cluster-headless.car-monit.svc.cluster.local
DNS.8=redis-cluster-5.redis-cluster-headless.car-monit.svc.cluster.local
DNS.9=localhost
IP.1=127.0.0.1
EOF
  openssl genrsa -out "$DIR/redis.key" 2048 >/dev/null 2>&1
  openssl req -new -key "$DIR/redis.key" -out "$DIR/redis.csr" -config "$DIR/san.cnf" >/dev/null 2>&1
  openssl x509 -req -in "$DIR/redis.csr" -CA "$DIR/ca.crt" -CAkey "$DIR/ca.key" -CAcreateserial \
    -out "$DIR/redis.crt" -days 730 -sha256 -extensions v3_req -extfile "$DIR/san.cnf" >/dev/null 2>&1
  chmod 600 "$DIR/ca.key" "$DIR/redis.key"
  rm -f "$DIR/truststore.jks"
  keytool -importcert -noprompt -alias redis-ca -file "$DIR/ca.crt" -keystore "$DIR/truststore.jks" -storepass changeit >/dev/null 2>&1
fi
echo "cert files:"; ls -l "$DIR" | grep -E 'ca.crt|redis.crt|truststore.jks'

echo "===== create secrets ====="
kubectl --context "$CTX" -n "$NS" create secret generic redis-tls \
  --from-file=ca.crt="$DIR/ca.crt" --from-file=redis.crt="$DIR/redis.crt" --from-file=redis.key="$DIR/redis.key" \
  --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1
kubectl --context "$CTX" -n "$NS" create secret generic redis-tls-client \
  --from-file=truststore.jks="$DIR/truststore.jks" \
  --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1
echo "--- cert SAN check ---"
openssl x509 -in "$DIR/redis.crt" -noout -ext subjectAltName 2>/dev/null | head -3
