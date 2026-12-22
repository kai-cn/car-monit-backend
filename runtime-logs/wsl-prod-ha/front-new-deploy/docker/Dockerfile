# @description WSL 生产部署 nginx+keepalived 高可用节点镜像
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:00:00
# @usage docker build -f deploy/wsl/docker/Dockerfile -t front-new/nginx-keepalived:1.0 deploy/wsl
FROM docker.1ms.run/library/nginx:alpine

# keepalived 提供 VRRP VIP 漂移；curl 用于 vrrp_script 健康检查；iproute2 用于确认 VIP 落点
RUN apk add --no-cache keepalived curl iproute2 \
    && mkdir -p /etc/keepalived /usr/share/nginx/html \
    && rm -f /etc/nginx/conf.d/default.conf

COPY nginx/default.conf /etc/nginx/conf.d/default.conf
COPY keepalived/keepalived-node1.conf /etc/keepalived/keepalived.conf.node1
COPY keepalived/keepalived-node2.conf /etc/keepalived/keepalived.conf.node2
# NOTE: 构建上下文位于 Windows 挂载盘时源文件可能是 0777，keepalived 2.3+ 会拒绝执行权限的配置文件
RUN chmod 0644 /etc/nginx/conf.d/default.conf /etc/keepalived/keepalived.conf.node1 /etc/keepalived/keepalived.conf.node2
COPY docker/start-ha.sh /ha/start-ha.sh
RUN chmod 0755 /ha/start-ha.sh

EXPOSE 80
# NOTE: keepalived 作为 PID1 常驻，nginx 作为同容器子进程运行；
#       这样模拟节点 nginx 故障时容器不会立即被重启，便于验证 VIP 漂移。
CMD ["/ha/start-ha.sh"]
