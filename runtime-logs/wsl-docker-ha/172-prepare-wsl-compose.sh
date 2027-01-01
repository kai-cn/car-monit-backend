#!/usr/bin/env bash
# @description 将 WSL Docker/Compose 集群部署配置同步到 /srv/compose/wsl-ha 并准备数据目录与 Flink 冒烟作业 jar：
#              1) 复制 compose 文件与 config.yaml；2) 创建并授权数据目录（Kafka uid 1000、ES uid 1000）；
#              3) 编译 SmokeJob 为 /srv/compose/wsl-ha/flink-jars/smoke.jar（离线，使用已有 flink-trail-tools jar）。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/172-prepare-wsl-compose.sh
# @dependencies WSL sudo、Docker、JDK 21（/usr/lib/jvm/java-21）、/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
set -euo pipefail
SRC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha
DST=/srv/compose/wsl-ha
TOOLS_JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
JAVAC=/usr/lib/jvm/java-21/bin/javac
JAR=/usr/lib/jvm/java-21/bin/jar

echo "[1/3] sync compose configs -> $DST"
sudo mkdir -p "$DST/flink-jars" "$DST/flink-single/data" "$DST/flink-ha/data"
sudo cp -f "$SRC/compose/"*.yml "$SRC/compose/"*.yaml "$DST/"
sudo chown -R "$(id -u):$(id -g)" "$DST"

echo "[2/3] data dirs"
for d in "$DST"/kafka-ha/node1 "$DST"/kafka-ha/node2 "$DST"/kafka-ha/node3; do
  sudo mkdir -p "$d"
  sudo chown -R 1000:1000 "$d"
done
for d in "$DST"/es-ha/node1 "$DST"/es-ha/node2 "$DST"/es-ha/node3; do
  sudo mkdir -p "$d"
  sudo chown -R 1000:1000 "$d"
  sudo chmod -R g+rwX "$d"
done
for d in "$DST"/flink-single/data "$DST"/flink-ha/data; do
  sudo mkdir -p "$d"
  sudo chmod -R a+rwX "$d"
done

echo "[2b/3] redis cluster conf & data dirs"
sudo mkdir -p "$DST/redis-ha/conf"
for p in 7000 7001 7002 7003 7004 7005; do
  bus=$((p + 10000))
  sed -e "s/__PORT__/$p/g" -e "s/__BUS__/$bus/g" \
    "$SRC/compose/redis-ha/redis.conf.tpl" | sudo tee "$DST/redis-ha/conf/redis-$p.conf" >/dev/null
  sudo mkdir -p "$DST/redis-ha/node-$p"
  sudo chmod 777 "$DST/redis-ha/node-$p"
done
sudo chown -R "$(id -u):$(id -g)" "$DST/redis-ha/conf"

echo "[2c/3] patroni pg-ha configs"
sudo mkdir -p "$DST/pg-ha"
for n in 1 2 3; do
  sed "s/__NODE__/$n/g" "$SRC/compose/pg-ha/patroni.yml.tpl" | sudo tee "$DST/pg-ha/patroni-$n.yml" >/dev/null
done
sudo chmod 644 "$DST/pg-ha"/patroni-*.yml
sudo chown "$(id -u):$(id -g)" "$DST/pg-ha"/patroni-*.yml

echo "[2d/3] lakehouse configs & contracts"
sudo mkdir -p "$DST/lakehouse/contracts" "$DST/lakehouse/samples" "$DST/lakehouse/warehouse"
sudo chmod 777 "$DST/lakehouse/samples" "$DST/lakehouse/warehouse"
# RustFS 容器以 uid/gid 10001 运行，bind 挂载目录需属主 10001（local/path 同样由 initContainer 修正）
sudo mkdir -p "$DST/rustfs/data" "$DST/rustfs/ha-data"
sudo chown -R 10001:10001 "$DST/rustfs"
sudo chmod 750 "$DST/rustfs/data" "$DST/rustfs/ha-data"
sudo cp -f "$SRC/compose/lakehouse/"* "$DST/lakehouse/"
sudo cp -f /mnt/d/work/IdeaProjects/car-monit-api/docs/unified-platform/appendix/D-来源注册表.json "$DST/lakehouse/registry.json"
sudo cp -rf /mnt/d/work/IdeaProjects/car-monit-api/contracts/unified-platform/json-schema/. "$DST/lakehouse/contracts/"
sudo mkdir -p "$DST/lakehouse/examples"
sudo cp -rf /mnt/d/work/IdeaProjects/car-monit-api/contracts/unified-platform/examples/. "$DST/lakehouse/examples/"
sudo chmod -R a+rX "$DST/lakehouse/contracts" "$DST/lakehouse/examples" "$DST/lakehouse/registry.json"

echo "[3/3] build smoke job jar"
[ -f "$TOOLS_JAR" ] || { echo "missing tools jar: $TOOLS_JAR" >&2; exit 2; }
[ -x "$JAVAC" ] || { echo "missing javac: $JAVAC" >&2; exit 2; }
TMP=$(mktemp -d)
cp "$SRC/smoke/SmokeJob.java" "$TMP/SmokeJob.java"
"$JAVAC" --release 17 -cp "$TOOLS_JAR" -d "$TMP/classes" "$TMP/SmokeJob.java"
"$JAR" cf "$DST/flink-jars/smoke.jar" -C "$TMP/classes" .
rm -rf "$TMP"
ls -lh "$DST/flink-jars/smoke.jar"
echo "--- $DST ---"
ls -la "$DST"
