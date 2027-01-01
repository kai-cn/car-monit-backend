# @description WSL Docker Compose PG 高可用镜像：基于 postgres:18.7，安装 Python3、Patroni 与 python-etcd（etcd v2 API，etcd 需 --enable-v2=true），
#              由 Patroni 管理流复制、etcd 选主与自动 failover。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:00:00
# @usage docker build --network host -t car-monit/patroni-pg18:1.0 -f compose/pg-ha/Dockerfile compose/pg-ha
# @dependencies postgres:18.7（本地已有）、Debian 源 apt、PyPI pip
FROM postgres:18.7

RUN set -eux; \
    apt-get update; \
    apt-get install -y --no-install-recommends python3 python3-pip curl ca-certificates; \
    rm -rf /var/lib/apt/lists/*; \
    pip3 install --break-system-packages --no-cache-dir patroni python-etcd psycopg2-binary; \
    python3 -c "import patroni, etcd, psycopg2; print('patroni ok')"

USER postgres
ENTRYPOINT ["/usr/local/bin/patroni"]
CMD ["/etc/patroni.yml"]
