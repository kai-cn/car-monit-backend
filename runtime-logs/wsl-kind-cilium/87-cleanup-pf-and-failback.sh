#!/usr/bin/env bash
# @description 清理占用端口转发的残留进程并重启 pf 服务；再做一次故障切换（-2→-1）验证 superuser 口令是否能随复制切主保留
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87-cleanup-pf-and-failback.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)

echo "===== 1. find port-18080..19989 holders ====="
sudo ss -ltnp 2>/dev/null | grep -E '18080|15432|19902|19989' || echo "(sudo ss none)"
for port in 18080 15432 19902 19989; do
  pids=$(sudo fuser -n tcp "$port" 2>/dev/null)
  if [ -n "$pids" ]; then
    echo "port $port holders: $pids"
    sudo kill -9 $pids 2>/dev/null || true
  fi
done
sleep 2

echo
echo "===== 2. restart pf service ====="
sudo systemctl restart car-monit-pf.service
sleep 12
echo "service=$(systemctl is-active car-monit-pf.service)"
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
echo "http front=$(curl -s -m 8 -o /dev/null -w '%{http_code}' http://127.0.0.1:18080/) backend_cap=$(curl -s -m 8 -o /dev/null -w '%{http_code}' http://127.0.0.1:19989/captchaImage)"
PGPASSWORD="$PGPW" psql -h 127.0.0.1 -p 15432 -U postgres -d traffic -At -c "select 'pg15432_ok role='||case when pg_is_in_recovery() then 'standby' else 'primary' end;" 2>&1

echo
echo "===== 3. failback test: kill current primary ====="
CUR=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
echo "primary_before=$CUR"
echo "postgres has_pw on primary: $(kubectl --context "$CTX" -n "$NS" exec "$CUR" -c postgres -- psql -U postgres -d traffic -At -c "select (rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
kubectl --context "$CTX" -n "$NS" delete pod "$CUR" --force --grace-period=0 2>&1
NEW=""
for i in $(seq 1 36); do
  prim=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
  phase=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] primary=$prim phase=$phase ready=$ready"
  if [ -n "$prim" ] && [ "$prim" != "$CUR" ] && [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ]; then
    NEW="$prim"
    break
  fi
  sleep 5
done
echo "new_primary=${NEW:-none}"
echo "cluster:"
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
if [ -n "$NEW" ]; then
  echo "new primary postgres has_pw: $(kubectl --context "$CTX" -n "$NS" exec "$NEW" -c postgres -- psql -U postgres -d traffic -At -c "select (rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
  echo "new primary tcp auth via rw: $(kubectl --context "$CTX" -n "$NS" exec "$NEW" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'rw_postgres_ok';" 2>&1 | tr '\n' ' ')"
  echo "replica role pw: $(kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -d traffic -At -c "select 'has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
  echo "trail_count=$(kubectl --context "$CTX" -n "$NS" exec "$NEW" -c postgres -- psql -U postgres -d traffic -At -c 'select count(*) from jl_data01.zdata_trail_fitting;' 2>&1 | tr -d '\r')"
fi
