# @description WSL Docker Compose Redis Cluster 单节点配置模板（6 节点 3 主 3 从，host 网络 7000-7005，AOF 持久化）；
#              由 172-prepare-wsl-compose.sh 替换 __PORT__ / __BUS__ 生成 /srv/compose/wsl-ha/redis-ha/conf/redis-<port>.conf
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:40:00
port __PORT__
bind 0.0.0.0
protected-mode no
daemonize no
dir /data
appendonly yes
appendfilename appendonly.aof
appendfsync everysec
cluster-enabled yes
cluster-config-file nodes.conf
cluster-node-timeout 5000
cluster-port __BUS__
cluster-announce-ip 127.0.0.1
cluster-announce-port __PORT__
cluster-announce-bus-port __BUS__
maxmemory 128mb
maxmemory-policy allkeys-lru
