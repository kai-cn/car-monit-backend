#!/usr/bin/env bash
# @description 用 Oracle Data Pump 导出 RVSYSTEM schema（203 张表，结构+数据+索引+约束），
#              并把 dmp 从容器内的 DATA_PUMP_DIR 复制到 WSL 持久目录 /srv/backups/oracle/。
# @author Tencent Hunyuan Hy
# @date 2026-12-03 22:35:00
# @usage bash runtime-logs/export-oracle-rvsystem.sh
# @dependencies oracle11g 容器运行中、实例 OPEN、expdp 可用
# @sideEffect 容器内生成 RVSYSTEM.dmp/expdp.log，WSL /srv/backups/oracle/ 生成带日期的归档副本。
set -uo pipefail

C=oracle11g
OH=/home/oracle/app/oracle/product/11.2.0/dbhome_2
DAY=$(date +%Y%m%d)
OUT=/srv/backups/oracle

echo '[1/4] 准备目录'
sudo mkdir -p "$OUT" && sudo chown -R dev:dev "$OUT"
# DATA_PUMP_DIR 在容器可写层，先确保 oracle 用户可写
docker exec "$C" bash -lc 'mkdir -p /home/oracle/app/oracle/admin/orcl/dpdump && chown -R oracle:oinstall /home/oracle/app/oracle/admin/orcl/dpdump'

echo '[2/4] 确保 system/oracle 可登录并导出 RVSYSTEM'
docker exec "$C" bash -lc "export ORACLE_HOME=$OH; export PATH=\$ORACLE_HOME/bin:\$PATH; export NLS_LANG=AMERICAN_AMERICA.AL32UTF8; printf 'alter user system identified by oracle;\n' | sqlplus -S / as sysdba >/dev/null; expdp system/oracle DIRECTORY=DATA_PUMP_DIR DUMPFILE=RVSYSTEM.dmp LOGFILE=expdp_rvsystem.log SCHEMAS=RVSYSTEM COMPRESSION=ALL PARALLEL=1" 2>&1 | tail -20

echo '[3/4] 检查导出结果'
docker exec "$C" bash -lc 'ls -lh /home/oracle/app/oracle/admin/orcl/dpdump/RVSYSTEM.dmp /home/oracle/app/oracle/admin/orcl/dpdump/expdp_rvsystem.log 2>&1'
docker exec "$C" bash -lc 'tail -8 /home/oracle/app/oracle/admin/orcl/dpdump/expdp_rvsystem.log 2>&1'

echo '[4/4] 复制到 WSL 持久目录'
docker cp "$C:/home/oracle/app/oracle/admin/orcl/dpdump/RVSYSTEM.dmp" "$OUT/RVSYSTEM-$DAY.dmp"
docker cp "$C:/home/oracle/app/oracle/admin/orcl/dpdump/expdp_rvsystem.log" "$OUT/expdp_rvsystem-$DAY.log"
ls -lh "$OUT/RVSYSTEM-$DAY.dmp" "$OUT/expdp_rvsystem-$DAY.log"
echo "[done] RVSYSTEM 导出完成: $OUT/RVSYSTEM-$DAY.dmp"
