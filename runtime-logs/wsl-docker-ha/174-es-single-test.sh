#!/usr/bin/env bash
# @description WSL docker compose 单机 Elasticsearch 实机验收（原 `/srv/compose/wsl-services/docker-compose.yml` 的 elasticsearch 服务）：
#              清理历史未受 compose 管理的 es9 同目录容器后由 compose 创建 es7（host 网络 9200，数据 /srv/es/data），
#              校验 green/单节点、建索引、写入/读取文档；完成后删除测试索引并停止容器。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/174-es-single-test.sh
# @dependencies WSL docker compose、/srv/compose/wsl-services/.env、docker.1ms.run/library/elasticsearch:9.5.7
set -u
COMPOSE_DIR=/srv/compose/wsl-services
COMPOSE=$COMPOSE_DIR/docker-compose.yml
CNAME=es9
IDX=cm-wsl-es-single

echo "===== 0. handle stale es9 container (not compose-managed, binds same /srv/es/data) ====="
if docker ps -a --format '{{.Names}}' | grep -qx es9; then
  st=$(docker inspect es9 --format '{{.State.Status}}')
  src=$(docker inspect es9 --format '{{range .Mounts}}{{.Source}} {{end}}')
  echo "stale_es9 status=$st mounts=$src"
  if [ "$st" = "running" ]; then
    echo "es9 is running; stop it before compose test"; docker stop es9 2>&1 | tail -1
  fi
  if echo "$src" | grep -q '/srv/es/data'; then
    docker rm es9 2>&1 | tail -1
  else
    echo "es9 mount missing /srv/es/data -> refuse to remove"; exit 2
  fi
fi

echo "===== 1. compose up elasticsearch ====="
cd "$COMPOSE_DIR"
docker compose -p wsl-services -f "$COMPOSE" up -d elasticsearch 2>&1 | tail -6
echo "--- ps ---"
docker compose -p wsl-services -f "$COMPOSE" ps elasticsearch 2>&1 | tail -4

echo "===== 2. wait health green (single node) ====="
ok=0
for i in $(seq 1 60); do
  h=$(curl -s -m 3 http://127.0.0.1:9200/_cluster/health 2>/dev/null || true)
  st=$(echo "$h" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo pending)
  echo "[$((i*2-2))s] health=$st"
  if [ "$st" = "green 1" ]; then ok=1; break; fi
  sleep 2
done
if [ "$ok" != 1 ]; then echo "ES SINGLE NOT READY"; docker logs --tail=80 "$CNAME" 2>&1 | tail -40; exit 1; fi
curl -s -m 5 'http://127.0.0.1:9200/_cat/nodes?v&h=name,node.role,heap.max,master' 2>&1

echo "===== 3. index + write/read ====="
curl -s -m 5 -XDELETE "http://127.0.0.1:9200/$IDX" >/dev/null 2>&1 || true
echo "create_index: $(curl -s -m 8 -XPUT "http://127.0.0.1:9200/$IDX" -H 'Content-Type: application/json' -d '{"settings":{"number_of_shards":1,"number_of_replicas":0}}')"
echo "put_doc: $(curl -s -m 8 -XPUT "http://127.0.0.1:9200/$IDX/_doc/1?refresh=true" -H 'Content-Type: application/json' -d '{"msg":"single-node-ok"}')"
echo "get_doc: $(curl -s -m 8 "http://127.0.0.1:9200/$IDX/_doc/1")"
echo "count: $(curl -s -m 8 "http://127.0.0.1:9200/$IDX/_count")"
curl -s -m 5 -XDELETE "http://127.0.0.1:9200/$IDX" >/dev/null 2>&1 || true

echo "===== 4. stop (keep container & data; restart via compose up -d elasticsearch) ====="
docker compose -p wsl-services -f "$COMPOSE" stop elasticsearch 2>&1 | tail -2
docker inspect "$CNAME" --format 'name={{.Name}} image={{.Config.Image}} data={{range .Mounts}}{{if eq .Destination "/usr/share/elasticsearch/data"}}{{.Source}}{{end}}{{end}}' 2>&1
echo "ES_SINGLE_OK"
