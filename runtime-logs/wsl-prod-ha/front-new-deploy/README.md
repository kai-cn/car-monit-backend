<!--
@description front-new WSL 生产部署配置说明：构建模式 .env.wsl、nginx+keepalived 双节点高可用架构、
             部署/切换/排障步骤与实测坑点。
@author Tencent Hunyuan Hy
@date 2026-12-22 11:50:00
@usage 见下方“快速复现”
-->
# front-new WSL 生产部署（nginx + keepalived 高可用）

## 1. 目录与架构

| 路径 | 说明 |
|---|---|
| `.env.wsl` | WSL 生产环境变量：`VUE_APP_BASE_API=/prod-api`，直链指向 `http://localhost:9989` |
| `build/build-wsl.js` | WSL 生产构建入口：`--mode wsl` + Node>=17 自动注入 `--openssl-legacy-provider` |
| `deploy/wsl/docker/Dockerfile` | 基于 `nginx:alpine` 安装 `keepalived/curl/iproute2` 的节点镜像 |
| `deploy/wsl/nginx/default.conf` | 静态站点 + `/prod-api/` 反向代理到 `http://172.30.50.1:9989/` + `/healthz` |
| `deploy/wsl/keepalived/keepalived-node{1,2}.conf` | VRRP 单播双节点配置（VRID 51，VIP `172.30.50.100/24`） |
| `deploy/wsl/docker-compose.yml` | 双容器 `front-new-nginx-ha1/ha2` 与独立网络 `front-new-ha-net` |
| `deploy/wsl/systemd/front-new-ha-vip-proxy.service` | WSL 宿主机 `0.0.0.0:8088 -> VIP:80` socat 入口 |
| `deploy/wsl/scripts/deploy-front.sh` | 复制构建产物到 `/srv/ha-web/front-new` 并 reload 双节点 nginx |
| `deploy/wsl/scripts/setup-ha.sh` | 构建镜像、启动双节点、安装入口并校验 VIP |
| `deploy/wsl/scripts/failover-test.sh` | 停止主节点 nginx 验证 VIP 漂移与回切 |

```
Windows/Chrome ──localhost:8088──> socat(WSL 原生 0.0.0.0:8088)
                                      │
                                      ▼
                        VIP 172.30.50.100:80 (VRRP VRID 51)
                     ┌────────────────┴────────────────┐
              ha1 172.30.50.11 (MASTER,prio 150)   ha2 172.30.50.12 (BACKUP,prio 100)
              nginx :80 + keepalived               nginx :80 + keepalived
                     └────────── /prod-api/ ──────────┘
                                      │ 172.30.50.1:9989
                                      ▼
                       car-monit-backend (systemd, 9989)
                                      │ 127.0.0.1:9902
                                      ▼
                       car-monit-api (systemd, 9902) ──> cmt-pg18 5433/traffic (jl_data01)
```

## 2. 快速复现（在 WSL 执行）

```bash
# 1) Windows 工作树构建生产包（Node 18 可用，无需更换旧 node-sass）
cd /mnt/d/work/IdeaProjects/car-monit-front-new
# Windows PowerShell 中执行：npm run build:wsl   产物：carmonitfront/

# 2) 部署静态产物到共享目录
bash deploy/wsl/scripts/deploy-front.sh

# 3) 构建并启动 nginx+keepalived 双节点 + 宿主机 8088 入口
bash deploy/wsl/scripts/setup-ha.sh

# 4) 验证 VIP 漂移/回切
bash deploy/wsl/scripts/failover-test.sh

# 5) 访问入口
#    Windows 浏览器：http://localhost:8088/
#    WSL 内验证 VIP：curl http://172.30.50.100/healthz
```

backend/api 由后端侧脚本启动（systemd）：`car-monit-backend.service`（9989）、`car-monit-api.service`（9902，数据源 `jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=jl_data01`）。完整搭建文档与证据见 backend 仓库 `runtime-logs/WSL-FRONT-NEW-PROD-HA-DEPLOY.md`。

## 3. 实测坑点与处理

1. **Node 18 构建旧项目失败隐患**：`node-sass@4.14.1` 仅带 `win32-x64-72`（Node 12）二进制，且 webpack 4 在 OpenSSL 3 下默认禁用 md4。处理：`vue.config.js` 的 scss loader 显式 `implementation: require('sass')`，`build/build-wsl.js` 在 Node>=17 时注入 `NODE_OPTIONS=--openssl-legacy-provider`。
2. **生产直链地址硬编码**：`static/config.js` 非开发环境原写死 `http://172.30.100.102:9989`。处理：支持 `VUE_APP_BASE_BACKEND_URL` 覆盖，默认仍保持历史生产地址，`.env.wsl` 指向 `http://localhost:9989`。
3. **WSL mirrored 网络无法直接访问 docker bridge VIP**：Windows 仅镜像 WSL 原生 `0.0.0.0` 监听，`172.30.50.100` 只能在 WSL 内访问。处理：加原生 socat systemd 单元监听 8088 转发到 VIP；HA 本身仍是双 nginx+keepalived。
4. **keepalived 2.3.4 拒绝执行权限的配置文件**：构建上下文位于 `/mnt/d`（drvfs 0777），`COPY` 后配置文件为可执行位，启动报 `Configuration file ... is not a regular non-executable file - skipping` 并重启循环。处理：Dockerfile 与启动脚本 `chmod 0644 keepalived.conf`。
5. **Dockerfile RUN 中 apk 访问网络**：使用 `DOCKER_BUILDKIT=0 docker build --network host` 规避 WSL 下构建阶段 DNS/代理问题（脚本已固化）。
6. **VIP 抢占权重**：主节点 `priority=150`、备 `100`，健康脚本失败 `weight -60` 使主降至 90，备节点才能接管；`preempt_delay 3` 控制恢复后回切。
7. **容器重启策略与故障模拟**：keepalived 作为容器 PID1、nginx 作为子进程，`nginx -s stop` 后容器不退出，便于稳定验证漂移；恢复时在容器内重新拉起 nginx。

## 4. 运维命令

```bash
docker ps --filter name=front-new-nginx-ha --format '{{.Names}} {{.Status}}'
docker exec front-new-nginx-ha1 sh -c 'ip -4 addr show eth0 | grep 172.30.50.100'
docker logs --tail 50 front-new-nginx-ha1
sudo systemctl status front-new-ha-vip-proxy
```
