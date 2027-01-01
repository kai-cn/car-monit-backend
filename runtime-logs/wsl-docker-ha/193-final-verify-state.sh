#!/usr/bin/env bash
# @description 本轮收尾复核：metrics-server（kubectl top）可用、kind CDC/Lakehouse 保持 HA（2 副本+PDB）、
#              Lakehouse 使用 RustFS S3 warehouse 且 NodePort 30081 可访问、原有 kind 生产组件健康；
#              WSL compose 配置可解析、测试容器全部停止无残留。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:20:00
set -u
CTX=kind-cilium-lab
k() { kubectl --context "$CTX" "$@"; }

echo "===== 1. apply CDC HA & verify ====="
k -n car-monit apply -f /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s/41a-flink-cdc-ha.yaml 2>&1 | tail -3
k -n car-monit rollout status deploy/car-monit-flink-cdc --timeout=120s 2>&1 | tail -1
k -n car-monit get pods -l app=car-monit-flink-cdc --no-headers | awk '{print " ", $1, $2, $3}'
k -n car-monit get pdb car-monit-flink-cdc-pdb -o jsonpath='cdc_pdb healthy={.status.currentHealthy}/{.status.desiredHealthy}'; echo

echo "===== 1b. metrics-server / kubectl top ====="
k get apiservice v1beta1.metrics.k8s.io -o jsonpath='metrics_api_available={.status.conditions[?(@.type=="Available")].status}'; echo
k top nodes 2>&1 | head -5
k -n car-monit top pods --no-headers 2>&1 | head -8

echo "===== 2. lakehouse HA verify (RustFS S3 warehouse) ====="
k -n lakehouse get deploy,pdb --no-headers 2>&1 | awk '{print " ", $1, $2, $3, $4, $5}'
RF=$(k -n lakehouse get pods -l app=rustfs --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "rustfs_pod=$RF buckets=$(k -n lakehouse exec "$RF" -- sh -c 'ls /data 2>/dev/null | tr "\n" ","' 2>/dev/null) files=$(k -n lakehouse exec "$RF" -- sh -c 'find /data -type f 2>/dev/null | wc -l' 2>/dev/null)"
AP=$(k -n lakehouse get pods -l app=lakehouse-api --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "api_pod=$AP"
k -n lakehouse exec "$AP" -- python -c "
import urllib.request as u, json
r=u.Request('http://127.0.0.1:8080/v1/status', headers={'X-Internal-Token':'local-dev-token-0123456789abcdef0123456789abcdef'})
d=json.load(u.urlopen(r, timeout=5))
print('lakehouse_status location=', (d.get('table') or {}).get('location'), 'offsets=', sum((d.get('committedOffsets') or {}).values()), 'snapshots=', (d.get('table') or {}).get('snapshots'), 'latestRows=', (d.get('latestBatch') or {}).get('rows'))
print('readyz=', u.urlopen('http://127.0.0.1:8080/readyz', timeout=5).read().decode()[:160])
"
NODE_IP=$(k get node cilium-lab-worker -o jsonpath='{.status.addresses[?(@.type=="InternalIP")].address}')
echo "lakehouse_nodeport=$(k -n lakehouse get svc lakehouse-api -o jsonpath='{.spec.type}:{.spec.ports[0].nodePort}') node_ip=$NODE_IP"
echo "nodeport_healthz=$(curl -s -m 5 -o /tmp/lh-healthz.txt -w '%{http_code}' "http://${NODE_IP}:30081/healthz" 2>/dev/null) body=$(head -c 100 /tmp/lh-healthz.txt 2>/dev/null)"

echo "===== 3. kind core clusters ====="
k -n car-monit get pods --no-headers | awk '$3!="Completed"{print " ", $1, $2, $3}' | head -40
echo "kafka: $(k -n car-monit exec kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-metadata-quorum.sh --bootstrap-server kafka-ha-0:9092 describe --status 2>/dev/null | grep -E 'LeaderId|CurrentVoters' | tr '\n' ' ')"
echo "es: $(k -n car-monit exec es-ha-0 -c es -- curl -s -m 5 http://127.0.0.1:9200/_cluster/health 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null)"
L=$(k -n car-monit get cm car-monit-flink-cluster-config-map -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
# NOTE: 不能用 `get pods -o wide | awk $6` 取 IP——重启次数超过 1 后 RESTARTS 列会带 "(47m ago)" 导致列偏移；
# 直接按 status.podIP 精确匹配 leader Pod。
JP=$(k -n car-monit get pods -l component=jobmanager -o jsonpath="{range .items[?(@.status.podIP=='$L')]}{.metadata.name}{end}" 2>/dev/null)
echo "flink_leader_pod=$JP leader_ip=$L job=$(k -n car-monit exec "$JP" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([(j.get('state'), j.get('tasks')) for j in d.get('jobs',[])])" 2>/dev/null)"

echo "===== 4. WSL docker compose configs valid ====="
cd /srv/compose/wsl-services && echo "wsl-services: $(docker compose -f docker-compose.yml config --services 2>&1 | tr '\n' ' ')"
for f in /srv/compose/wsl-ha/*.yml; do
  if docker compose --env-file /srv/compose/wsl-services/.env -f "$f" config >/dev/null 2>&1; then echo "OK $(basename "$f"): $(docker compose --env-file /srv/compose/wsl-services/.env -f "$f" config --services 2>/dev/null | tr '\n' ' ')"; else echo "INVALID $f"; fi
done

echo "===== 5. stop WSL single kafka/pg18 (baseline stopped; compose up starts) ====="
cd /srv/compose/wsl-services
docker compose -p wsl-services -f docker-compose.yml stop kafka pg18 2>&1 | tail -2
echo "--- running non-kind containers ---"
docker ps --format '{{.Names}} {{.Status}}' | grep -v '^cilium-lab' || true
echo "--- WSL test containers (should be none) ---"
docker ps -a --format '{{.Names}} {{.Status}}' | grep -E 'wsl-(redis|pg|lakehouse|cdc|lh-)' || echo "(none running/test leftovers)"
free -m | head -2
