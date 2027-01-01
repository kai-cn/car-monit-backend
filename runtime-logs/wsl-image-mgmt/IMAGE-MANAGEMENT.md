<!--
@description WSL Docker 与 kind 三节点镜像副本盘点、4 份重复成因与单副本/最小副本管理方案。
@author Tencent Hunyuan Hy
@date 2027-01-02 18:45:00
@usage 配合 195~199 盘点脚本使用；执行删除类命令前先核对保留集合并备份需要的镜像。
@dependencies WSL Docker、kind 集群 cilium-lab、kind 节点 crictl/containerd
-->

# WSL Docker 与 kind 镜像副本管理

## 1. 现状盘点（2027-01-02，脚本 195/196/197）

| 存储位置 | 占用 | 说明 |
|---|---|---|
| 宿主 Docker `/var/lib/docker` | 63 镜像 / 17.85GB，其中可回收 9.13GB（51%） | 包含历史构建产物、CNCF 组件镜像、WSL compose 所需镜像 |
| `cilium-lab-control-plane` `/var/lib/containerd` | 15GB / 37 镜像 | kind 节点内独立 containerd 存储（content blobs + overlayfs 解压快照） |
| `cilium-lab-worker` `/var/lib/containerd` | 17GB / 47 镜像 | 同上 |
| `cilium-lab-worker2` `/var/lib/containerd` | 19GB / 50 镜像 | 同上 |

镜像重复的根因：
1. Docker 与 kind 节点是 **4 个独立的镜像存储**：宿主 Docker 一套，每个 kind 节点容器内的 containerd 各一套。
2. `kind load docker-image` 默认把镜像**一次性导入全部 3 个节点**，宿主 Docker 里的原镜像还保留着 → 同一镜像 4 份（host + 3 节点）。
3. 节点 containerd 同时保存压缩 blob 与解压后的 overlayfs 快照，所以 `du /var/lib/containerd`（15~19GB）大于 `crictl images` 汇总（7.6~9.1GB）。
4. 多个镜像 tag 指向同一 image ID（如 `docker.1ms.run/library/elasticsearch:9.5.7` 与 `elasticsearch:9.5.7`）不会额外占磁盘；只有不同存储/ID 才真正重复。
5. 历史 CNCF 栈镜像（grafana 1.43GB、prometheus/operator/otel/keda/kyverno/argocd/loki 等）、旧版应用镜像（`jib-80ecb43b`/`jib-faf53a8f`/`jib-07fc087a`、`flink-tools:kind-cluster/kind-sentinel` 等）布满 3 个节点与宿主 Docker，是空间浪费的大头。
6. 控制面节点带 `node-role.kubernetes.io/control-plane:NoSchedule` 污点，只运行系统 Pod；但业务镜像（Kafka/ES/Flink/Lakehouse/CDC/应用等）也被 `kind load` 塞进了 control-plane，属于纯冗余。

## 2. 先明确限制：3 节点 + 本地 containerd 下"严格一份"的边界

- 当前 `kindest/node:v1.32.2` 节点内只有 `overlayfs` 快照器，未内置 stargz/nydus 等远端懒加载插件（`/usr/bin`、`/usr/local/bin` 均无）。
- 容器运行时必须能在**运行该 Pod 的节点本地**挂载镜像层；因此"某个镜像在 N 个节点上运行"就至少需要 N 份本地层。仅把镜像放到本地 registry 并不能消除各运行节点的本地解压层。
- 不改变集群形态/快照器时，能做到的最小副本：
  - 只调度在 1 个节点的镜像（如 lakehouse 固定 `cilium-lab-worker`）：**1 份**（仅该节点；宿主/control-plane/另一 worker 删除）；
  - 需要 2 个 worker 的镜像（如 CDC 2 副本、反亲和 Pod）：**2 份**（worker/worker2）；
  - 3 节点都要运行的镜像（如 kafka/es/flink 的 HA 三副本）：**3 份**（仅 worker 可用时 control-plane 可再省 1 份）；
  - 本地 registry / 宿主 Docker 只作为"源"，不应再保留已导入节点的搬运副本。

## 3. 方案 A（推荐立刻做）：清冗余 + 按节点最小集 + 本地 registry 按需拉取

### 3.1 清理未使用镜像

宿主 Docker（只保留 `/srv/compose/wsl-services` 与 `/srv/compose/wsl-ha` 引用的镜像 + 构建基础镜像 + 运行中容器镜像，清单见 `197`）：

```bash
# 先清理无 tag 悬空镜像（不删有 tag 的 compose 镜像）
docker image prune -f
# 再逐个删除明显未引用的大镜像/旧版本 tag（先确认不在 197 的保留清单中）
# 例：grafana/loki/kyverno/argocd/keda/prometheus/otel/k3d/k3s/mongo/mysql:9.7.4.1/seaweedfs 与旧 jib tag
docker rmi <image-id>
```

kind 节点（按"节点上实际 Pod/系统组件引用的镜像集合 + pause:3.10 + local-path-helper"保留）：

```bash
# 查看某节点镜像与使用情况
docker exec cilium-lab-control-plane crictl images
docker exec cilium-lab-control-plane crictl ps -a
# 仅删除确认未使用的镜像（按 ID 删除；注意别删 pause、CNI、local-path-helper 与 initContainer 镜像）
docker exec cilium-lab-control-plane crictl rmi <image-id>
```

说明：CNCF 组件若已被缩容到 0 但仍希望后续离线恢复，应在其宿主/Docker registry 保存一份，而不是在 3 个 kind 节点各留一份。

### 3.2 控制面与按节点加载

- 控制面带 `NoSchedule` 污点，只保留系统镜像；所有业务镜像（Kafka/ES/Flink/Lakehouse/CDC/应用/CNI 以外的）都可从 control-plane 删除。
- 以后使用 `kind load` 时按需指定节点，不要全量导入：

```bash
kind load docker-image car-monit-lakehouse:kind --name cilium-lab --nodes cilium-lab-worker
kind load docker-image tabulario/iceberg-rest:1.6.0 --name cilium-lab --nodes cilium-lab-worker
kind load docker-image car-monit/flink-cdc:kind --name cilium-lab --nodes cilium-lab-worker,cilium-lab-worker2
```

- 已全量导入的 lakehouse 相关镜像可从 `cilium-lab-control-plane`、`cilium-lab-worker2` 移除（该工作负载 `nodeSelector` 固定 worker，删除前确认无 Pod 引用）。
- 节点内镜像清理后如内容未立即回收，可等 containerd GC 或执行 `ctr -n k8s.io content prune references`（以节点内可用子命令为准）。

### 3.3 本地 registry 作为唯一镜像源

WSL 已有 `car-monit-registry`（`registry:2`，宿主 `:5000`）：

1. 接入 kind 网络，让节点可解析/访问：
   ```bash
   docker network connect kind car-monit-registry
   # kind 网络网段 172.19.0.0/16；可用 kind 网关 172.19.0.1:5000 或容器名 car-monit-registry:5000
   ```
2. 每个需要镜像的节点在 `/etc/containerd/certs.d/<registry>/hosts.toml` 增加本地 registry 配置（当前 `docker.io/hosts.toml` 已由 kind 配置挂载提供镜像加速），将 `http://car-monit-registry:5000` 配为 mirror（`capabilities = ["pull","resolve"]`），重启节点 containerd 或新 pod 生效。
3. 自定义/构建镜像先 `docker push` 到本地 registry（如 `localhost:5000/library/car-monit-lakehouse:kind`、`localhost:5000/car-monit/flink-cdc:kind`），清单里可改为 `car-monit-registry:5000/...` 或使用 registry mirror。
4. 删除宿主 Docker 中仅用于搬运的副本和 kind 节点上预加载副本，节点启动 Pod 时按需拉取；只运行该镜像的节点才保留本地层。
5. 非 Docker Hub 源（`quay.io`/`ghcr.io`/`registry.k8s.io`）需各自单独的 hosts.toml 或保留为 kind load。

**效果**：消除"宿主 Docker + 3 节点"的 4 份冗余；每个镜像 = 本地 registry 1 份源 + 实际运行该镜像的节点若干份。

## 4. 方案 B：若要物理上严格 1 份（3 节点共享）

1. **远端懒加载快照器（eStargz / Nydus）**：镜像只存本地 registry 一份，节点按需拉取 chunk 并做本地缓存；需要自定义 kindest/node 镜像（加入 stargz-snapshotter 或 nydus-snapshotter 二进制 + containerd 配置 + stargz/nydus snapshotter），当前内置节点镜像不支持，改造成本较高，适合后续正式化。
2. **单节点 kind 日常开发**：日常只需单节点时用 1 节点 kind（配合本地 registry），只有做 HA/反亲和/故障切换验收时才临时 3 节点；这是当前 WSL 12GB 环境最实用的"单份"方案。
3. **迁移到共享镜像存储的宿主 K8s**：如 k3s/kubeadm + 宿主 containerd（并让 Docker 使用同一 containerd image store，或只保留一套 CLI 管理），可避免 kind 每节点独立容器存储；但会失去与 kind 三节点编排实验的隔离性。
4. 结论：在当前 kind 3 节点（overlayfs + 每节点独立 containerd）约束下，**运行在多个节点上的镜像不可能只保留 1 份物理文件**；能达到的最优是：
   - 运行单节点负载：严格 1 份；
   - 双节点负载：2 份（配合本地 registry 不再额外保留宿主 Docker 搬运副本）；
   - 全节点负载：3 份（同理不保留宿主副本），或采用方案 B 的懒加载实现"1 份源 + 少量本地缓存"。

## 5. 可复用盘点/校验脚本

- `195-image-inventory.sh`：宿主 Docker、各节点 containerd/crictl 镜像数量与重复检查。
- `196-image-usage-analysis.sh`：各节点 containerd 占用、集群实际使用镜像、各节点未使用镜像候选。
- `197-required-images.sh`：汇总 WSL compose 引用镜像与宿主 Docker 清单。
- `198-probe-node-config.sh`：检查节点 containerd 快照器/镜像源配置与本地 registry 网络。
- `199-node-pods-images.sh`：按节点列出 Pod 镜像与工作负载引用的全部镜像。
