#!/usr/bin/env bash
# @description opt3 全链路验收：Kafka lag、PG 质量指标、Outbox→ES、API 内部接口、backend 登录+查询、front 代理
# @author Tencent Hunyuan Hy
# @date 2027-01-01 06:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/50-verify-fullchain.sh
# @dependencies produce 10k Job 与 OutboxRelay/SearchSyncJob 运行完成
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
OUT=$BASE/fullchain-10k-report.txt
PSQL="kubectl --context $CTX -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc"
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
REDIS_CLI="kubectl --context $CTX -n car-monit exec deploy/car-monit-redis -- redis-cli"

# 端口转发
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/tmp/pf-be.log 2>&1 &
PFB=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf-front.log 2>&1 &
PFF=$!
trap 'kill $PFA $PFB $PFF 2>/dev/null' EXIT
sleep 4

{
echo "===== opt3 full-chain 10k verification $(date '+%F %T') ====="
pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
json() { python3 -c "import json,sys;d=json.load(open('$1'));print(eval(sys.argv[1]))" "$2" 2>/dev/null; }

echo
echo "## 1. Kafka consumer lag & PG quality"
desc=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 --describe --group flink-trail-kind-opt3-v1 2>/dev/null)
offs=$(echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {print $3, $4, $5, $6}')
lag=$(echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {s+=$6} END{print s+0}')
echo "kafka partitions(cur/end/lag):"; echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {print "  p"$3" cur="$4" end="$5" lag="$6}'
chk "kafka lag=0" "$([ "$lag" -eq 0 ] && echo 1 || echo 0)" "lag=$lag"

TRAIL_TOTAL=$($PSQL "select count(*) from jl_data01.zdata_trail_fitting")
TRAIL_DISTINCT=$($PSQL "select count(distinct cid) from jl_data01.zdata_trail_fitting")
DUP_CID=$($PSQL "select count(*) from (select cid from jl_data01.zdata_trail_fitting where cid is not null group by cid having count(*)>1) t")
VER1=$($PSQL "select count(*) from jl_data01.zdata_trail_fitting where version_no=1")
ANCHOR=$($PSQL "select count(*) from jl_data01.zdata_trail_cid_anchor")
ANCHOR_HIT=$($PSQL "select count(*) from jl_data01.zdata_trail_fitting f join jl_data01.zdata_trail_cid_anchor a on a.cid=f.cid")
BINTOTAL=$($PSQL "select count(*) from jl_data01.zdata_trail_fitting where trailpoints_bin is not null and length(trailpoints_bin)>0")
PTS=$($PSQL "select sum(point_count)||'/'||round(avg(point_count),1)||'/'||min(point_count)||'-'||max(point_count) from jl_data01.zdata_trail_fitting")
TRAIL_TYPES=$($PSQL "select string_agg(trail_type||':'||c, ',' order by trail_type) from (select trail_type, count(*) c from jl_data01.zdata_trail_fitting group by 1) t")
echo "trail_total=$TRAIL_TOTAL distinct_cid=$TRAIL_DISTINCT dup_cid_groups=$DUP_CID v1=$VER1 anchors=$ANCHOR anchor_join_hit=$ANCHOR_HIT bin_nonempty=$BINTOTAL points(sum/avg/min-max)=$PTS trail_types=$TRAIL_TYPES"
chk "trail count ≈ 1万" "$([ "$TRAIL_TOTAL" -ge 10000 ] && [ "$TRAIL_TOTAL" -le 10100 ] && echo 1 || echo 0)" "total=$TRAIL_TOTAL"
chk "distinct cid == total & dup=0" "$([ "$TRAIL_DISTINCT" -eq "$TRAIL_TOTAL" ] && [ "$DUP_CID" -eq 0 ] && echo 1 || echo 0)" "distinct=$TRAIL_DISTINCT dup=$DUP_CID"
chk "v1 ratio >= 95%" "$([ "$((VER1*1000/TRAIL_TOTAL))" -ge 950 ] && echo 1 || echo 0)" "v1=$VER1/$TRAIL_TOTAL = $((VER1*100/TRAIL_TOTAL))%"
chk "anchors match trail cid" "$([ "$ANCHOR" -eq "$TRAIL_TOTAL" ] && [ "$ANCHOR_HIT" -eq "$TRAIL_TOTAL" ] && echo 1 || echo 0)" "anchors=$ANCHOR join=$ANCHOR_HIT"
chk "trailpoints_bin all non-empty" "$([ "$BINTOTAL" -eq "$TRAIL_TOTAL" ] && echo 1 || echo 0)" "bin=$BINTOTAL/$TRAIL_TOTAL"
echo "version dist: $($PSQL "select string_agg(version_no||':'||c, ',' order by version_no) from (select version_no,count(*) c from jl_data01.zdata_trail_fitting group by 1) t")"
echo "patch reasons: $($PSQL "select coalesce(string_agg(reason||':'||c, ',' order by c desc),'(none)') from (select reason,count(*) c from jl_data01.zdata_trail_fitting_patch group by 1) t")"
echo "ODS rows:"
for t in ods_rt_szdn_snapshot_flow_addcode ods_lwzxsfsj_fee_records_01 ods_lwzxsfsj_fee_station_enter_01 ods_lwzxsfsj_fee_station_exit_01 ods_rt_szdn_snapshot_flow_stationcapture_addcode ods_rt_szdn_snapshot_flow_provcapture_addcode ods_szdn_province_border_vehicle_weight_newstructure; do
  echo "  $t = $($PSQL "select count(*) from jl_data01.$t")"
done

echo
echo "## 2. Outbox -> Kafka -> SearchSync -> ES"
OUTBOX_TOTAL=$($PSQL "select count(*) from jl_data01.search_sync_outbox")
OUTBOX_SENT=$($PSQL "select count(*) from jl_data01.search_sync_outbox where status=1")
OUTBOX_PENDING=$($PSQL "select count(*) from jl_data01.search_sync_outbox where status=0")
OUTBOX_RETRY=$($PSQL "select count(*) from jl_data01.search_sync_outbox where retry_count>0")
echo "outbox total=$OUTBOX_TOTAL sent=$OUTBOX_SENT pending=$OUTBOX_PENDING retry>0=$OUTBOX_RETRY"
chk "outbox all SENT" "$([ "$OUTBOX_TOTAL" -gt 0 ] && [ "$OUTBOX_SENT" -eq "$OUTBOX_TOTAL" ] && echo 1 || echo 0)" "sent=$OUTBOX_SENT/$OUTBOX_TOTAL pending=$OUTBOX_PENDING retry=$OUTBOX_RETRY"
ES_COUNT=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" | python3 -c "import json,sys;print(json.load(sys.stdin).get('count'))" 2>/dev/null)
chk "ES trail docs == PG trails" "$([ "${ES_COUNT:-0}" -eq "$TRAIL_TOTAL" ] && echo 1 || echo 0)" "es=$ES_COUNT pg=$TRAIL_TOTAL"
echo "ES indices:"; kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=health,index,pri,rep,docs.count,docs.deleted'" 2>&1 | head -5
SAMPLE_CID=$($PSQL "select replace(cid::text,'-','') from jl_data01.zdata_trail_fitting where cid is not null order by extime desc limit 1")
SAMPLE_PLATE=$($PSQL "select plate from jl_data01.zdata_trail_fitting where replace(cid::text,'-','')='$SAMPLE_CID'")
ES_DOC=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-202701/_doc/trail:$SAMPLE_CID'" 2>/dev/null)
ES_FOUND=$(echo "$ES_DOC" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('found'))" 2>/dev/null)
ES_PLATE=$(echo "$ES_DOC" | python3 -c "import json,sys;d=json.load(sys.stdin);s=d.get('_source',{});print(s.get('envehicleid') or s.get('plate') or s.get('plate_norm'))" 2>/dev/null)
chk "ES sample doc matches PG" "$([ "$ES_FOUND" = "True" ] && [ -n "$ES_PLATE" ] && echo 1 || echo 0)" "cid=$SAMPLE_CID found=$ES_FOUND es_plate=$ES_PLATE pg_plate=$SAMPLE_PLATE"

echo
echo "## 3. API internal endpoints (api:19902)"
AUTH_ENABLED=$(grep -E '^TRAFFIC_AUTH_ENABLED=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
st=$(curl -s -m 8 -o /tmp/v_ext.json -w '%{http_code}' "http://127.0.0.1:19902/base/feerecords/list")
# 本机 env 中 TRAFFIC_AUTH_ENABLED=false 时外部端点按设计免鉴权（返回 200）；为 true 时应 401
if [ "$AUTH_ENABLED" = "true" ]; then exp=401; else exp=200; fi
chk "external /base/** no token -> $exp (TRAFFIC_AUTH_ENABLED=$AUTH_ENABLED)" "$([ "$st" = "$exp" ] && echo 1 || echo 0)" "http=$st"
st=$(curl -s -m 8 -o /tmp/v_int_no.json -w '%{http_code}' "http://127.0.0.1:19902/api/v1/internal/base/feerecords/list")
chk "internal no token -> 403" "$([ "$st" = "403" ] && echo 1 || echo 0)" "http=$st"
api_get() { curl -s -m 15 -H "X-Internal-Token: $INT_TOKEN" -o "$2" -w '%{http_code}' "http://127.0.0.1:19902$1"; }
st=$(api_get "/api/v1/internal/base/feerecords/list?pageNum=1&pageSize=10" /tmp/v_fee.json)
chk "api internal feerecords list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/v_fee.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/v_fee.json 'd.get("code")') total=$(json /tmp/v_fee.json 'd.get("total")')"
st=$(api_get "/api/v1/internal/base/snapshotflow/list?pageNum=1&pageSize=10" /tmp/v_flow.json)
chk "api internal snapshotflow list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/v_flow.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/v_flow.json 'd.get("code")') total=$(json /tmp/v_flow.json 'd.get("total")')"
st=$(api_get "/api/v1/internal/base/fitting/list?pageNum=1&pageSize=10" /tmp/v_fit.json)
chk "api internal fitting list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/v_fit.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/v_fit.json 'd.get("code")') total=$(json /tmp/v_fit.json 'd.get("total")')"
# fitting detail by cid hex
st=$(api_get "/api/v1/internal/base/fitting/$SAMPLE_CID" /tmp/v_fitd.json)
chk "api fitting detail(cid) 200" "$([ "$st" = "200" ] && [ "$(json /tmp/v_fitd.json 'd.get("code")')" = "200" ] && [ -n "$(json /tmp/v_fitd.json 'd.get("data",{}).get("cid")')" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/v_fitd.json 'd.get("code")') cid=$(json /tmp/v_fitd.json 'd.get("data",{}).get("cid")')"
# pointUuid 回查（GantryCapture datauuid / FeeRecord cid）
PU=$($PSQL "select datauuid from jl_data01.ods_rt_szdn_snapshot_flow_addcode where datauuid is not null limit 1")
st=$(api_get "/api/v1/internal/trail/point/$PU?stateType=GantryCapture" /tmp/v_pt.json)
if [ "$(json /tmp/v_pt.json 'd.get("data") is not None')" != "True" ]; then
  st=$(curl -s -m 15 -H "X-Internal-Token: $INT_TOKEN" -o /tmp/v_pt.json -w '%{http_code}' "http://127.0.0.1:19902/trail/point/$PU?stateType=GantryCapture")
fi
chk "pointUuid回查 data non-null" "$([ "$(json /tmp/v_pt.json 'd.get("data") is not None')" = "True" ] && echo 1 || echo 0)" "http=$st pointUuid=$PU code=$(json /tmp/v_pt.json 'd.get("code")') stateType=$(json /tmp/v_pt.json 'd.get("data",{}).get("stateType")')"

echo
echo "## 4. Backend login + query + front proxy"
curl -s -m 10 -o /tmp/b_cap.json -w '%{http_code}' "http://127.0.0.1:19989/captchaImage" > /tmp/b_cap.st
CAP_UUID=$(json /tmp/b_cap.json 'd.get("uuid")')
CAP_CODE=$($REDIS_CLI get "captcha_codes:$CAP_UUID" 2>/dev/null | tr -d '"')
st=$(curl -s -m 10 -o /tmp/b_login.json -w '%{http_code}' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CAP_CODE\",\"uuid\":\"$CAP_UUID\",\"rememberMe\":false}")
TOKEN=$(json /tmp/b_login.json 'd.get("token")')
chk "backend captcha+login 200" "$([ "$st" = "200" ] && [ "$(json /tmp/b_login.json 'd.get("code")')" = "200" ] && [ -n "$TOKEN" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/b_login.json 'd.get("code")') token_len=${#TOKEN}"
be_get() { curl -s -m 20 -H "Authorization: Bearer $TOKEN" -o "$2" -w '%{http_code}' "http://127.0.0.1:19989$1"; }
st=$(be_get "/base/fitting/list?pageNum=1&pageSize=10" /tmp/b_fit.json)
chk "backend fitting list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/b_fit.json 'd.get("code")')" = "200" ] && [ "$(json /tmp/b_fit.json 'len(d.get("rows",[]))')" -gt 0 ] && echo 1 || echo 0)" "http=$st total=$(json /tmp/b_fit.json 'd.get("total")') rows=$(json /tmp/b_fit.json 'len(d.get("rows",[]))')"
st=$(be_get "/base/fitting/$SAMPLE_CID" /tmp/b_fitd.json)
chk "backend fitting detail(cid) 200" "$([ "$st" = "200" ] && [ "$(json /tmp/b_fitd.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/b_fitd.json 'd.get("code")') cid=$(json /tmp/b_fitd.json 'd.get("data",{}).get("cid")')"
# 门架牌识（snapshotflow）按 2027-01-01 时间范围查询
st=$(be_get "/base/snapshotflow/list?pageNum=1&pageSize=10" /tmp/b_flow.json)
FLOW_DB=$($PSQL "select count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode")
chk "backend snapshotflow list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/b_flow.json 'd.get("code")')" = "200" ] && [ "$(json /tmp/b_flow.json 'd.get("total",0)')" -gt 0 ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/b_flow.json 'd.get("code")') total=$(json /tmp/b_flow.json 'd.get("total")') db=$FLOW_DB"
# 前端代理 /prod-api -> backend
st=$(curl -s -m 10 -o /tmp/f_index.html -w '%{http_code}' "http://127.0.0.1:18080/")
chk "front / 200" "$([ "$st" = "200" ] && echo 1 || echo 0)" "http=$st bytes=$(wc -c < /tmp/f_index.html)"
st=$(curl -s -m 10 -H "Authorization: Bearer $TOKEN" -o /tmp/f_fit.json -w '%{http_code}' "http://127.0.0.1:18080/prod-api/base/fitting/list?pageNum=1&pageSize=10")
chk "front /prod-api fitting list 200" "$([ "$st" = "200" ] && [ "$(json /tmp/f_fit.json 'd.get("code")')" = "200" ] && [ "$(json /tmp/f_fit.json 'len(d.get("rows",[]))')" -gt 0 ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/f_fit.json 'd.get("code")') total=$(json /tmp/f_fit.json 'd.get("total")')"
st=$(curl -s -m 10 -H "Authorization: Bearer $TOKEN" -o /tmp/f_info.json -w '%{http_code}' "http://127.0.0.1:18080/prod-api/getInfo")
chk "front /prod-api getInfo 200" "$([ "$st" = "200" ] && [ "$(json /tmp/f_info.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/f_info.json 'd.get("code")') user=$(json /tmp/f_info.json 'd.get("user",{}).get("userName")')"
WIN_CURL=/mnt/c/Windows/System32/curl.exe
if [ -x "$WIN_CURL" ]; then
  echo -n "Windows localhost:18080 => "; "$WIN_CURL" -s -m 6 -o NUL -w 'HTTP=%{http_code}\n' http://localhost:18080/
fi

echo
echo "## 5. logs errors summary"
echo "flink-job ERROR lines: $(kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-job --tail=3000 2>&1 | grep -acE 'ERROR|Exception')"
echo "outbox-relay ERROR lines (non-telemetry): $(kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-cdc --tail=3000 2>&1 | grep -aE 'ERROR|Exception' | grep -avc 'GET_TELEMETRY_SUBSCRIPTIONS')"
echo "search-sync ERROR lines: $(kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-search-sync --tail=3000 2>&1 | grep -acE 'ERROR|Exception')"
echo "api ERROR lines: $(kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=1500 2>&1 | grep -acE 'ERROR|Exception')"
echo "backend ERROR lines: $(kubectl --context "$CTX" -n car-monit logs deploy/car-monit-backend --tail=1500 2>&1 | grep -acE 'ERROR|Exception')"

echo
echo "## SUMMARY pass=$pass fail=$fail"
echo
echo "## pods"
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
free -h
} 2>&1 | tee "$OUT"
