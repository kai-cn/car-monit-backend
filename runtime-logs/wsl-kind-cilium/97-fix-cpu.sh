#!/usr/bin/env bash
# @description 修复 WSL CPU 异常：停用并禁用遗留宿主 java systemd 服务（崩溃重启循环），重写 car-monit-pf 为按端口独立守护避免空转
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/97-fix-cpu.sh
# @dependencies 应用已全部运行在 Kind 集群，宿主旧 9902/9989 服务不再需要；端口转发 18080/15432/19902/19989 由 car-monit-pf 提供
set -u

echo "===== 1. before: legacy service restart counters ====="
for s in car-monit-backend.service car-monit-api.service; do
  echo "$s: $(systemctl show "$s" -p NRestarts -p ActiveState -p SubState 2>/dev/null | tr '\n' ' ')"
done

echo
echo "===== 2. stop & disable legacy WSL host java services (superseded by Kind deployments) ====="
sudo systemctl stop car-monit-backend.service car-monit-api.service 2>&1
sudo systemctl disable car-monit-backend.service car-monit-api.service 2>&1
sleep 2
for s in car-monit-backend.service car-monit-api.service; do
  echo "$s: $(systemctl show "$s" -p ActiveState -p SubState -p UnitFileState 2>/dev/null | tr '\n' ' ')"
done
echo "legacy java processes: $(pgrep -fc 'ruoyi-admin.jar|pro-business-api' || true)"

echo
echo "===== 3. rewrite car-monit-pf.sh as per-port supervisor (no cross-kill, no wait -n spin) ====="
sudo tee /usr/local/sbin/car-monit-pf.sh >/dev/null <<'EOF'
#!/usr/bin/env bash
# car-monit 端口转发：每个端口独立守护进程，单条退出只重启自己（2s 退避），日志写 /tmp/car-monit-pf.log
set -u
CTX=kind-cilium-lab
NS=car-monit
LOG=/tmp/car-monit-pf.log

# 等待集群 API 就绪再启动转发
for i in $(seq 1 60); do
  kubectl --context "$CTX" version >/dev/null 2>&1 && break
  sleep 5
done

supervise() {
  local name="$1" svc="$2" mapping="$3" rc
  while true; do
    kubectl --context "$CTX" -n "$NS" port-forward "svc/$svc" "$mapping" >>"$LOG" 2>&1
    rc=$?
    echo "$(date '+%F %T') [$name] port-forward exited rc=$rc, restart in 2s" >>"$LOG"
    sleep 2
  done
}

supervise front   car-monit-front    18080:80   &
supervise pgha    car-monit-pg-ha-rw 15432:5432 &
supervise api     car-monit-api      19902:9902 &
supervise backend car-monit-backend  19989:9989 &
wait
EOF
sudo chmod +x /usr/local/sbin/car-monit-pf.sh
sudo systemctl restart car-monit-pf.service
sleep 8
echo "pf service=$(systemctl is-active car-monit-pf.service)"
echo "pf log:"; cat /tmp/car-monit-pf.log 2>/dev/null | tail -8 || true

echo
echo "===== 4. immediate check: 4 listeners + 4 live kubectl children ====="
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
MAINPID=$(systemctl show car-monit-pf.service -p MainPID --value)
echo "pf mainpid=$MAINPID child kubectl count=$(pgrep -P "$MAINPID" -f kubectl | wc -l)"
