#!/bin/bash
# @description 只读检查 og7 (openGauss 7.0.0) 容器当前状态：进程/CPU、数据库实例状态、日志中的 WAL 崩溃恢复迹象、磁盘 I/O、om_monitor 与维护标记文件。不做任何修改。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 20:00:00
echo '===== 1. CONTAINER STATS ====='
docker stats --no-stream --format 'table {{.Names}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.BlockIO}}' og7 2>/dev/null
echo '===== 2. CONTAINER PROCESSES ====='
docker exec og7 ps -eo pid,ppid,user,%cpu,%mem,etime,stat,comm --sort=-%cpu 2>/dev/null | head -25
echo '===== 3. DB INSTANCE STATUS ====='
docker exec -u 70 og7 bash -c 'source /home/omm/.bashrc 2>/dev/null; gs_ctl status -D /var/lib/opengauss/data 2>&1 | head -30' 2>/dev/null
echo '===== 4. RECENT DB LOG (recovery keywords) ====='
docker exec og7 bash -c 'find /var/lib/opengauss/data/log -name "*.log" -type f -mmin -120 2>/dev/null | head -5' 2>/dev/null
docker exec og7 bash -c 'for f in $(find /var/lib/opengauss/data/log -name "*.log" -type f -mmin -120 2>/dev/null | head -3); do echo ---$f---; tail -40 "$f" 2>/dev/null; done' 2>/dev/null
echo '===== 5. RECOVERY KEYWORDS IN ALL RECENT LOGS ====='
docker exec og7 bash -c 'grep -riE "recovery|replay|wal|redo|crash|abort|startup|archive" /var/lib/opengauss/data/log --include="*.log" 2>/dev/null | tail -40' 2>/dev/null
echo '===== 6. IO / DISK ====='
docker exec og7 bash -c 'cat /proc/$(docker exec og7 pgrep -f "gaussdb -D" | head -1)/io 2>/dev/null' 2>/dev/null
docker exec og7 df -h /var/lib/opengauss/data 2>/dev/null
echo '===== 7. MONITOR / MAINTAIN FILE ====='
docker exec og7 bash -c 'ps -ef | grep -E "om_monitor|entrypoint.sh" | grep -v grep' 2>/dev/null
docker exec og7 bash -c 'grep -rn "cluster_maintain_file=" /usr/local/bin/*.sh 2>/dev/null' 2>/dev/null
