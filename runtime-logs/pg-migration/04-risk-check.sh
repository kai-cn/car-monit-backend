#!/usr/bin/env bash
# @description 迁移风险点精查：标识符大小写/保留字、零日期、默认值、视图、blob、unsigned、enum
set -uo pipefail
MYSQL_PW=$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')
M() { docker exec -e MYSQL_PWD="$MYSQL_PW" mysql8.0 mysql -uroot -N -e "$1"; }

echo "===== 1. 含大写字母的表名/列名 ====="
M "select concat('TABLE:',table_name) from information_schema.tables where table_schema='carmonitdb' and binary table_name regexp '[A-Z]'
   union all
   select concat('COL:',table_name,'.',column_name) from information_schema.columns where table_schema='carmonitdb' and binary column_name regexp '[A-Z]';"
echo "(空=无)"
echo
echo "===== 2. PG 保留字冲突的表名/列名 ====="
M "select concat('TABLE:',table_name) from information_schema.tables t
   where table_schema='carmonitdb' and lower(table_name) in ('user','order','table','group','select','from','where','check','default','column','key','desc','limit','offset','authorization','grant','references','unique','primary','check','with','window','value','values','range','rows','row','current_date','current_time','current_timestamp','current_user','session_user','localtime','localtimestamp','freeze','ilike','similar','some','both','leading','trailing','placing','variadic','verbose','lateral','natural','inner','outer','join','on','or','not','null','true','false','case','when','then','else','end','do','as','is','in','to','using','cast','collate','constraint','initially','intersect','union','except','returning','only','overlaps','array','asymmetric','symmetric','analyse','analyze','any','all','also','and','call','concurrently','create','current_role','current_schema','current_catalog','deferrable','desc','distinct','exclude','fetch','for','foreign','from','having','into','local','new','off','old','parallel','precision','prepare','primary','real','recursive','row','session_user','table','to','update','user','vacuum','values','variadic','view','xmlattributes','xmlconcat','xmlelement','xmlexists','xmlforest','xmlnamespaces','xmlparse','xmlpi','xmlroot','xmlserialize','xmltable')
   union all
   select concat('COL:',table_name,'.',column_name) from information_schema.columns c
   where table_schema='carmonitdb' and lower(column_name) in ('user','order','table','group','select','from','where','check','default','column','key','desc','limit','offset','authorization','grant','references','unique','primary','with','window','value','values','range','rows','row','current_date','current_time','current_timestamp','current_user','session_user','localtime','localtimestamp','freeze','ilike','similar','some','both','leading','trailing','placing','variadic','verbose','lateral','natural','inner','outer','join','on','or','not','null','true','false','case','when','then','else','end','do','as','is','in','to','using','cast','collate','constraint','initially','intersect','union','except','returning','only','overlaps','array','asymmetric','symmetric','analyse','analyze','any','all','also','and','call','concurrently','create','current_role','current_schema','current_catalog','deferrable','distinct','exclude','fetch','for','foreign','having','into','local','new','off','old','parallel','precision','prepare','real','recursive','update','vacuum','view');"
echo "(空=无)"
echo
echo "===== 3. 零日期列（含 0000-00-00 / 部分零）====="
for spec in "0000-00-00 00:00:00" "0000-00-00" "2025-00-00"; do :; done
M "select table_name, column_name, column_type, column_default from information_schema.columns
   where table_schema='carmonitdb' and (column_default like '0000-00-00%' or column_default like '%0000-00-00%');"
echo "(需进一步扫数据) "
echo
echo "===== 4. 各表是否存在零日期数据（抽样主要 datetime/timestamp 列）====="
for t in $(M "select distinct table_name from information_schema.columns where table_schema='carmonitdb' and data_type in ('datetime','timestamp','date');"); do
  cols=$(M "select group_concat(concat('\`',column_name,'\`') separator ',') from information_schema.columns where table_schema='carmonitdb' and table_name='$t' and data_type in ('datetime','timestamp','date');")
  cond=$(echo "$cols" | tr ',' '\n' | sed 's/.*/& = 0 OR & LIKE \x272025-00%\x27 OR & LIKE \x270000-%\x27/' | paste -sd '|' -)
  cnt=$(M "select count(*) from carmonitdb.\`$t\` where $cond;" 2>/dev/null || echo "ERR")
  [ "$cnt" != "0" ] && echo "  $t 零日期行数=$cnt"
done
echo
echo "===== 5. 列默认值情况 ====="
M "select data_type, ifnull(column_default,'<null>') d, extra, count(*) from information_schema.columns
   where table_schema='carmonitdb' and column_default is not null group by 1,2,3 order by 4 desc limit 25;"
echo
echo "===== 6. unsigned / enum / set / json 列 ====="
M "select data_type, column_type, count(*) from information_schema.columns where table_schema='carmonitdb'
   and (column_type like '%unsigned%' or data_type in ('enum','set','json','bit','year','time')) group by 1,2;"
echo "(空=无)"
echo
echo "===== 7. 视图定义 ====="
M "select table_name from information_schema.views where table_schema='carmonitdb';"
M "select view_definition from information_schema.views where table_schema='carmonitdb'\\G"
echo
echo "===== 8. blob 列明细 ====="
M "select table_name, column_name, column_type from information_schema.columns where table_schema='carmonitdb' and data_type in ('blob','longblob','mediumblob');"
echo
echo "===== 9. 外键明细 ====="
M "select table_name, column_name, referenced_table_name, referenced_column_name from information_schema.key_column_usage
   where table_schema='carmonitdb' and referenced_table_name is not null;"
echo
echo "===== 10. 索引明细（非 PRIMARY，前 30）====="
M "select table_name, index_name, non_unique, group_concat(column_name order by seq_in_index) from information_schema.statistics
   where table_schema='carmonitdb' and index_name<>'PRIMARY' group by table_name,index_name,non_unique limit 30;"
