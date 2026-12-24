#!/usr/bin/env bash
# @description backend 切 PG 后的接口冒烟：验证码->登录->核心列表接口
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/smoke-backend-pg.sh [password]
set -uo pipefail
BASE=http://127.0.0.1:9989
PWD_=${1:-admin123}

json_get() { python3 -c 'import sys,json;d=json.load(sys.stdin);print(d.get(sys.argv[1],"") if isinstance(d,dict) else "")' "$1"; }

CAP=$(curl -s "$BASE/captchaImage")
UUID=$(printf '%s' "$CAP" | json_get uuid)
CODE=$(docker exec redis-single redis-cli --raw GET "captcha_codes:$UUID" | tr -d '\r\n"' )
echo "captcha uuid=${UUID:0:8}... code=${CODE}"

LOGIN=$(curl -s -X POST "$BASE/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"admin\",\"password\":\"$PWD_\",\"code\":\"$CODE\",\"uuid\":\"$UUID\"}")
echo "login -> $(printf '%s' "$LOGIN" | head -c 300)"
TOKEN=$(printf '%s' "$LOGIN" | json_get token)
[ -n "$TOKEN" ] || { echo "登录失败，后续接口跳过"; exit 1; }

api() {
  local path=$1
  local body
  body=$(curl -s -H "Authorization: Bearer $TOKEN" "$BASE$path")
  local code
  code=$(printf '%s' "$body" | json_get code)
  local msg
  msg=$(printf '%s' "$body" | json_get msg)
  printf '%-46s code=%-4s msg=%-28s %s\n' "$path" "${code:-?}" "${msg:0:28}" "$(printf '%s' "$body" | head -c 120)"
}

for p in \
  "/getInfo" \
  "/getRouters" \
  "/system/user/list?pageNum=1&pageSize=5" \
  "/system/role/list?pageNum=1&pageSize=5" \
  "/system/menu/list" \
  "/system/dept/list" \
  "/system/post/list" \
  "/system/config/list?pageNum=1&pageSize=5" \
  "/system/dict/type/list?pageNum=1&pageSize=5" \
  "/system/dict/data/type/sys_normal_disable" \
  "/system/notice/list?pageNum=1&pageSize=5" \
  "/monitor/logininfor/list?pageNum=1&pageSize=5" \
  "/monitor/operlog/list?pageNum=1&pageSize=5" \
  "/manager/carinfo/list?pageNum=1&pageSize=5" \
  "/manager/routeinfo/list?pageNum=1&pageSize=5" \
  "/base/section/list?pageNum=1&pageSize=5" \
  "/base/gantry/list?pageNum=1&pageSize=5" \
  "/base/snapshotflow/list?pageNum=1&pageSize=5" \
  "/manager/aduitfree/list?pageNum=1&pageSize=5" \
  "/manager/confimfree/list?pageNum=1&pageSize=5" \
  "/manager/exceptrecord/list?pageNum=1&pageSize=5" \
  "/manager/carwarning/list?pageNum=1&pageSize=5" \
  "/monitor/job/list?pageNum=1&pageSize=5" \
  "/system/user/list?pageNum=1&pageSize=5&beginTime=2026-01-01&endTime=2026-12-31" \
  "/monitor/logininfor/list?pageNum=1&pageSize=5&beginTime=2026-12-01&endTime=2026-12-23" \
  "/monitor/operlog/list?pageNum=1&pageSize=5&beginTime=2026-12-01&endTime=2026-12-23" \
  "/system/role/authUser/allocatedList?roleId=2&pageNum=1&pageSize=5" \
  "/system/user/authRole/1" \
  "/system/menu/treeselect" \
  "/system/dept/treeselect" \
  "/system/user/profile" \
  "/system/dict/type/optionselect" \
  "/manager/aduitfree/incomeDetailList?pageNum=1&pageSize=5" \
  "/manager/confimfree/listCount?carNo=%E8%B5%A3A" \
  "/manager/exceptrecord/list?pageNum=1&pageSize=5&escapedType=1" \
  "/manager/bigScreen/carStatistics" \
  "/manager/bigScreen/carAudit?applyTime1=2026-01-01&applyTime2=2026-12-20" \
  "/manager/bigScreen/incomeStatistic?applyTime1=2026-01-01&applyTime2=2026-12-20" \
  "/manager/bigScreen/topTen?applyTime1=2026-01-01&applyTime2=2026-12-20" \
  "/manager/bigScreen/orgList?applyTime1=2026-01-01&applyTime2=2026-12-20" \
  "/manager/bigScreen/carWarning" \
  "/manager/bigScreen/sectionList" \
  "/monitor/online/list?pageNum=1&pageSize=5" \
  "/monitor/server" \
  "/monitor/cache" \
  "/system/file/list?pageNum=1&pageSize=5" \
  "/system/dict/data/list?pageNum=1&pageSize=5" \
  "/manager/feerecord/list?pageNum=1&pageSize=5" \
  "/manager/querylog/list?pageNum=1&pageSize=5" \
  "/manager/busstest/list?pageNum=1&pageSize=5" \
  "/flow/applyinfo/list?pageNum=1&pageSize=5" \
  "/flow/currentnode/list?pageNum=1&pageSize=5" \
  "/flow/flowlist/list?pageNum=1&pageSize=5" \
  "/flow/flowname/list?pageNum=1&pageSize=5" \
  "/flow/flowtemplate/list?pageNum=1&pageSize=5" \
  "/flow/messageinfo/list?pageNum=1&pageSize=5" \
  "/flow/messagedispose/list?pageNum=1&pageSize=5" \
  "/base/config/list?pageNum=1&pageSize=5" \
  "/base/configServiceArea/list?pageNum=1&pageSize=5" \
  "/base/feeGantry/list?pageNum=1&pageSize=5" \
  "/base/feerecords/list?pageNum=1&pageSize=5" \
  "/base/feeStationEnter/list?pageNum=1&pageSize=5" \
  "/base/feestationexit/list?pageNum=1&pageSize=5" \
  "/base/fwqjcxx/list?pageNum=1&pageSize=5" \
  "/base/sfzjcxx/list?pageNum=1&pageSize=5" \
  "/base/sfsjcxx/list?pageNum=1&pageSize=5" \
  "/base/gantryIp/list?pageNum=1&pageSize=5" \
  "/base/toll/list?pageNum=1&pageSize=5" \
  "/base/tollStationIp/list?pageNum=1&pageSize=5" \
  "/base/org/list?pageNum=1&pageSize=5" \
  "/base/geometry/list?pageNum=1&pageSize=5" \
  "/base/location/list?pageNum=1&pageSize=5" \
  "/base/fitting/list?pageNum=1&pageSize=5" \
  "/base/trailtracks/list?pageNum=1&pageSize=5" \
  "/base/vehicleweight/list?pageNum=1&pageSize=5" \
  "/base/provcapture/list?pageNum=1&pageSize=5" \
  "/base/stationcapture/list?pageNum=1&pageSize=5" \
  "/base/cdc/status" \
  "/monitor/jobLog/list?pageNum=1&pageSize=5" \
  "/monitor/bigscreen/metrics" \
  "/monitor/bigscreen/switches" \
  "/system/dept/getList" \
  "/system/dept/treeselectNew" \
  "/flow/messageinfo/list?flag=mydb&pageNum=1&pageSize=5" \
  "/flow/messageinfo/list?flag=myyb&pageNum=1&pageSize=5" \
  "/flow/messageinfo/list?flag=myyj&pageNum=1&pageSize=5" \
  "/flow/messageinfo/list?flag=myxx&pageNum=1&pageSize=5" \
  "/tool/gen/list?pageNum=1&pageSize=5" \
  ; do
  api "$p"
done

# 写入链路：新增/查询/删除一个字典类型（验证 identity 自增与事务）
add=$(curl -s -X POST "$BASE/system/dict/type" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"dictName":"PG迁移验证","dictType":"pg_migrate_probe","status":"0","remark":"临时数据"}')
echo "新增字典类型 -> $(printf '%s' "$add" | head -c 160)"
list=$(curl -s -H "Authorization: Bearer $TOKEN" "$BASE/system/dict/type/list?dictType=pg_migrate_probe")
echo "查询新增字典 -> $(printf '%s' "$list" | head -c 300)"
DICT_ID=$(printf '%s' "$list" | python3 -c 'import sys,json;d=json.load(sys.stdin);print((d.get("rows") or [{}])[0].get("dictId",""))')
if [ -n "$DICT_ID" ]; then
  del=$(curl -s -X DELETE -H "Authorization: Bearer $TOKEN" "$BASE/system/dict/type/$DICT_ID")
  echo "删除新增字典 -> $(printf '%s' "$del" | head -c 160)"
fi
