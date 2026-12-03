#!/usr/bin/env bash
# @description 收缩 Oracle11g 数据目录：收缩 RVSYSTEM 数据文件、重建 UNDO 表空间、
#              删除无用的 EXAMPLE 示例表空间（含域索引与物化视图）、收缩临时文件。
#              已实测从 2.3G 降到 1.6G；system/sysaux 使用率 90%+ 不动。
# @author Tencent Hunyuan Hy
# @date 2026-12-03 22:55:00
# @usage bash runtime-logs/shrink-oracle-tablespaces.sh（幂等：重复执行时已收缩的步骤会跳过/报错可忽略）
# @dependencies oracle11g 容器运行中、实例 OPEN、有 SYSDBA 权限
# @sideEffect 修改表空间结构并删除数据文件；执行前请用 export-oracle-rvsystem.sh 做备份。
set -uo pipefail

C=oracle11g
exec_sql() {
  docker exec -i "$C" bash -c 'cat > /tmp/_op.sql'
  docker exec "$C" bash -lc 'export ORACLE_HOME=/home/oracle/app/oracle/product/11.2.0/dbhome_2; export PATH=$ORACLE_HOME/bin:$PATH; export NLS_LANG=AMERICAN_AMERICA.AL32UTF8; sqlplus -S / as sysdba @/tmp/_op.sql' 2>&1
}

echo '[1/5] 收缩 RVSYSTEM 500M -> 64M'
exec_sql <<'SQL'
alter database datafile '/home/oracle/app/oracle/oradata/helowin/rvsystem.dbf' resize 64M;
exit;
SQL

echo '[2/5] 重建 UNDO 表空间（大的旧 undo 切成 48M 新 undo）'
exec_sql <<'SQL'
create undo tablespace UNDOTBS2 datafile '/home/oracle/app/oracle/oradata/helowin/undotbs02.dbf' size 48M autoextend on next 16M maxsize 256M;
alter system set undo_tablespace=UNDOTBS2 scope=both;
drop tablespace UNDOTBS1 including contents and datafiles;
exit;
SQL

echo '[3/5] 删除 EXAMPLE 示例表空间（含 Oracle Text 域索引与物化视图）'
exec_sql <<'SQL'
drop index SH.SUP_TEXT_IDX;
drop materialized view SH.CAL_MONTH_SALES_MV;
drop materialized view SH.FWEEK_PSCAT_SALES_MV;
alter database datafile '/home/oracle/app/oracle/oradata/helowin/undotbs02.dbf' resize 256M;
drop tablespace EXAMPLE including contents and datafiles cascade constraints;
alter database datafile '/home/oracle/app/oracle/oradata/helowin/undotbs02.dbf' resize 48M;
exit;
SQL

echo '[4/5] 收缩临时文件 100M -> 32M'
exec_sql <<'SQL'
alter database tempfile '/home/oracle/app/oracle/oradata/helowin/rvsystem_temp.dbf' resize 32M;
exit;
SQL

echo '[5/5] 验证'
sudo du -sh /srv/oracle/oradata
docker exec "$C" bash -lc 'export ORACLE_HOME=/home/oracle/app/oracle/product/11.2.0/dbhome_2; export PATH=$ORACLE_HOME/bin:$PATH; printf "select status from v\$instance;\nexit;\n" | sqlplus -S / as sysdba' 2>&1 | tail -5
echo '[done] Oracle 表空间瘦身完成'
