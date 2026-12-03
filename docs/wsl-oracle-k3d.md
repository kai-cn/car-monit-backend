<!--
@description 记录 WSL 镜像网络下 Oracle11g 容器重建与 k3d 集群影响分析。
@author Tencent Hunyuan Hy
@date 2026-12-03 21:55:00
-->

# WSL 镜像模式下 Oracle11g 重建与 k3d 影响分析（2026-12-03）

## 1. Oracle11g 问题与修复

Windows 26H2 + WSL 镜像网络后，Oracle 容器正常（数据库 opened），但 Windows
`localhost:1521` 超时。原因：bridge 容器的 docker-proxy 绑定 `0.0.0.0:1521`，
镜像网络不会把该端口共享到 Windows localhost。

修复脚本 `runtime-logs/wsl-recreate-oracle-hostnet.sh`：

- 重建为 `--network host` + `--restart unless-stopped`
- 数据目录 `/srv/oracle/oradata`（2.3G）bind mount 原样复用，数据完整保留
- 验证：WSL 1521=OPEN、Windows 1521=True、容器 Up、数据 2.3G 不变

## 2. k3d 受镜像模式影响分析

现状：集群 `v3`（1 server + 2 agents），4 个容器全部 bridge 网络，serverlb 映射
`6443 -> 0.0.0.0:40623`，集群数据在 Docker volumes 中，当前全部停止。

| 场景 | 影响 | 说明 |
|---|---|---|
| k3d 容器内通信 | 无 | 走独立 k3d-v3 bridge 网络 |
| 集群数据 | 无 | 在 Docker volumes 中 |
| Windows 访问 6443 | 受影响 | bridge 端口不镜像到 Windows localhost |
| 端口冲突 | 无 | Oracle 1521/MySQL 3307/Gauss 5432 与 6443 不冲突 |

解决方案（按需）：

1. 只在 WSL 内用 kubectl：`k3d kubeconfig get v3 > ~/.kube/config`
2. Windows 需访问：用 `wsl-expose-ports-to-windows.sh` 的 socat 模式转发 6443（如 16443）

## 3. 内存配置

`.wslconfig` 多次被重置为 4GB（当前仅剩 1.5G 可用，不足以跑 Java 服务）。
本次已改回 `memory=8GB / swap=6GB`，**需 `wsl --shutdown` 后重启才生效**。

## 4. 相关脚本

`wsl-recreate-oracle-hostnet.sh` / `wsl-recreate-db-hostnet.sh` /
`wsl-recreate-es-hostnet.sh` / `wsl-recreate-kafka-hostnet.sh` /
`wsl-expose-ports-to-windows.sh`
