#!/bin/sh
# @description HA 容器启动入口：按 HA_NODE_ID 选择 keepalived 配置，后台启动 nginx，
#              keepalived 作为 PID1 前台运行（nginx 故障时容器不退出，便于 VIP 漂移验证）。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:00:00
set -e
NODE_ID="${HA_NODE_ID:-1}"
cp "/etc/keepalived/keepalived.conf.node${NODE_ID}" /etc/keepalived/keepalived.conf
chmod 0644 /etc/keepalived/keepalived.conf
nginx -g 'daemon off;' &
exec keepalived --dont-fork --log-console -f /etc/keepalived/keepalived.conf
