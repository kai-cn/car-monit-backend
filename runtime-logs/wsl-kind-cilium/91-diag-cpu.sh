#!/usr/bin/env bash
# @description WSL CPU 异常诊断：负载、TOP 进程、systemd cgroup、docker 容器 CPU、kind 节点内容器 CPU、k8s 资源热点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/91-diag-cpu.sh
set -u
CTX=kind-cilium-lab

echo "===== 1. load / uptime / nproc ====="
uptime; nproc; free -h | head -2

echo
echo "===== 2. top 15 CPU processes (2 samples, 2s interval) ====="
ps -eo pid,ppid,pcpu,pmem,etimes,comm,args --sort=-pcpu | head -16

echo
echo "===== 3. systemd cgtop (top 12) ====="
systemd-cgtop -n 2 -d 2 --batch 2>/dev/null | head -18 || true

echo
echo "===== 4. docker stats (all containers, snapshot) ====="
docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.PIDs}}' 2>/dev/null | head -40

echo
echo "===== 5. kind node inner top (crictl stats) ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "--- $n"
  docker exec "$n" crictl stats 2>/dev/null | awk 'NR==1 || $2+0>0.5 {print}' | head -15
done

echo
echo "===== 6. running pods across namespaces (non-completed) ====="
kubectl --context "$CTX" get pods -A --field-selector=status.phase=Running --no-headers 2>/dev/null | awk '{print $1}' | sort | uniq -c | sort -rn | head -15

echo
echo "===== 7. car-monit-pf service ====="
systemctl status car-monit-pf.service --no-pager -n 3 2>&1 | grep -E 'Active:|CPU:|Memory:' | head -5
ps -eo pid,etimes,pcpu,args | grep -E 'car-monit-pf|port-forward' | grep -v grep | head -10

echo
echo "===== 8. kubelet/containerd CPU inside nodes (top 5 proc per node) ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "--- $n"
  docker exec "$n" sh -c 'ps -eo pcpu,pid,comm,args --sort=-pcpu | head -6' 2>/dev/null
done

echo
echo "===== 9. wasm/spin? suspicious cron/systemd timers ====="
systemctl list-units --type=service --state=running --no-pager --no-legend 2>/dev/null | head -25
