# @description WSL Docker Compose PG HA 节点 Patroni 配置模板（etcd v2 协调，3 节点流复制）；
#              由 172-prepare-wsl-compose.sh 将 __NODE__ 替换为 1/2/3 写入 /srv/compose/wsl-ha/pg-ha/patroni-<n>.yml。
#              NOTE: 口令/令牌仅为本地 WSL 验证用演示值，禁止用于生产环境。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 14:00:00
scope: wsl-car-monit-pg-ha
namespace: /service/
name: pg__NODE__
restapi:
  listen: 0.0.0.0:8008
  connect_address: pg__NODE__:8008
etcd:
  hosts: etcd1:2379,etcd2:2379,etcd3:2379
bootstrap:
  dcs:
    ttl: 15
    loop_wait: 5
    retry_timeout: 5
    maximum_lag_on_failover: 1048576
    check_timeline: true
    synchronous_mode: false
    postgresql:
      use_pg_rewind: true
      use_slots: true
      parameters:
        max_connections: 100
        wal_level: replica
        hot_standby: "on"
        max_wal_senders: 10
        max_replication_slots: 10
        wal_log_hints: "on"
        log_destination: stderr
  initdb:
    - encoding: UTF8
    - data-checksums
  pg_hba:
    - local all all trust
    - host replication replicator 0.0.0.0/0 scram-sha-256
    - host all all 0.0.0.0/0 scram-sha-256
  users:
    admin:
      password: wsl_ha_admin_2027
      options: [superuser]
    replicator:
      password: wsl_ha_repl_2027
      options: [replication]
postgresql:
  listen: 0.0.0.0:5432
  connect_address: pg__NODE__:5432
  data_dir: /var/lib/postgresql/pgdata
  bin_dir: /usr/lib/postgresql/18/bin
  authentication:
    replication:
      username: replicator
      password: wsl_ha_repl_2027
    superuser:
      username: postgres
      password: wsl_ha_admin_2027
  parameters:
    unix_socket_directories: /tmp
