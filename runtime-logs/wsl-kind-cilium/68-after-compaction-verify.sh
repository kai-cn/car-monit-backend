#!/usr/bin/env bash
# @description vhdx 压缩后开机验证：docker/kind-node-ips 自启、节点 IP 固定、Pod 恢复、数据留存与入口冒烟
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/68-after-compaction-verify.sh
set -u
CTX=kind-cilium-lab
echo "== wait docker/kind-node-ips =="
for i in $(seq 1 30); do systemctl is-active --quiet docker && break; sleep 2; done
systemctl is-active docker kind-node-ips 2>&1 | tr '\n' ' '; echo
sleep 20
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n ip="
  docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' "$n" 2>/dev/null || echo "not-running"
done
echo
for i in $(seq 1 40); do
  notready=$(kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "[poll $i] non-ready=$notready"
  [ "$notready" -le 2 ] && break
  sleep 12
done
echo
echo "== car-monit pods =="
kubectl --context "$CTX" -n car-monit get pods --no-headers -o wide | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== data persistence check =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select 'pg_trails',count(*) from jl_data01.zdata_trail_fitting"
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null || echo es_not_ready
echo
echo "== smoke front =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf.log 2>&1 &
PF=$!
sleep 4
echo -n "front /prod-api/captchaImage => "; curl -sS -m 10 -o /tmp/c.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/captchaImage; head -c 40 /tmp/c.json; echo
kill $PF 2>/dev/null || true
free -h | head -2
