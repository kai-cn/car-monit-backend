#!/usr/bin/env bash
# @description 最终就绪确认：全部 Pod Ready、ES/PG 数据、front 登录入口冒烟
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/69-final-ready.sh
set -u
CTX=kind-cilium-lab
for i in $(seq 1 30); do
  notready=$(kubectl --context "$CTX" -n car-monit get pods --no-headers | grep -cEv 'Running|Completed')
  [ "$notready" -le 0 ] && break
  echo "[poll $i] car-monit non-ready=$notready"; sleep 15
done
echo
kubectl --context "$CTX" -n car-monit get pods --no-headers | awk '{printf "%s %s %s\n",$1,$2,$3}'
echo
echo -n "pg_trails="; kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting"
echo -n "es_docs="; kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null
echo -n "es_cluster="; kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cluster/health?filter_path=status'" 2>/dev/null
echo
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf.log 2>&1 &
PF=$!
sleep 4
echo -n "front / => "; curl -sS -m 10 -o /dev/null -w 'HTTP=%{http_code}\n' http://127.0.0.1:18080/
echo -n "front /prod-api/captchaImage => "; curl -sS -m 10 -o /tmp/c.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/captchaImage; head -c 40 /tmp/c.json; echo
kill $PF 2>/dev/null || true
echo -n "Windows localhost:18080 => "; /mnt/c/Windows/System32/curl.exe -s -m 8 -o NUL -w 'HTTP=%{http_code}\n' http://localhost:18080/ || true
free -h | head -2
