#!/usr/bin/env bash
# @description 诊断端口转发循环：查看当前 kubectl 进程命令行/存活时长，并逐个手工测试 4 条 port-forward 是否能稳定监听
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/90c-diag-pf-loop.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. current kubectl processes (full cmd) ====="
ps -eo pid,etimes,args | grep -E 'kubectl.*port-forward' | grep -v grep | head -10

echo
echo "===== 2. listeners in /proc/net/tcp ====="
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done

echo
echo "===== 3. pause pf service briefly and test each forward manually ====="
sudo systemctl stop car-monit-pf.service
sleep 3
for spec in "car-monit-front 18080:80" "car-monit-pg-ha-rw 15432:5432" "car-monit-api 19902:9902" "car-monit-backend 19989:9989"; do
  set -- $spec
  svc=$1; ports=$2
  echo "--- test $svc $ports (6s)"
  out=$(timeout 6 kubectl --context "$CTX" -n "$NS" port-forward "svc/$svc" "$ports" 2>&1 | head -4)
  echo "$out"
  sleep 1
done

echo
echo "===== 4. restart pf service ====="
sudo systemctl start car-monit-pf.service
sleep 8
echo "service=$(systemctl is-active car-monit-pf.service)"
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
