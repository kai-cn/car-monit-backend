<!--
@description 在 WSL2 + Kind 上搭建 Cilium 集群并分步部署 CNCF 组件（本机实测修正版）
@author Tencent Hunyuan Hy
@date 2027-01-01 00:56:00
@usage 按阶段 0→3 顺序执行，每阶段完成验证通过后再进入下一阶段
@dependencies WSL2(openEuler 24.03 LTS-SP4 实测)、Docker 25.0.3、kind v0.27.0、kubectl、helm v3.16.3、cilium-cli v0.20.3
-->

# 在 WSL2 + Kind 上搭建 Cilium 集群并分步部署 CNCF 组件

> 本版基于本机 `openEuler-24.03-LTS-SP4` WSL2 环境实测修订（已完整跑通），修正了原稿中会导致失败的配置项，并补充了镜像、内核模块、组件版本与 Windows 访问路径等实测约束。
> 完整可执行脚本与验收输出见 `runtime-logs/wsl-kind-cilium/`（`01`~`15` 编号脚本与 `final-report.txt`）。

## 任务

在 WSL2 环境中用 Kind 搭建 **1 个 control-plane + 2 个 worker** 的集群，Pod CIDR `10.42.0.0/16`、Service CIDR `10.43.0.0/16`，**禁用 Kind 默认 CNI 和 kube-proxy**，由 Cilium 接管网络。随后按顺序部署 Argo CD、Kyverno、OpenTelemetry Collector、Prometheus、Loki、Grafana 和 KEDA。

## 角色与行为准则

- 每一步执行后必须输出验证结果，**不得跳过验证直接进入下一步**。
- 遇到 WSL2/Kind 兼容性问题时暂停并报告，给出修复方案，确认后再继续。
- 绝不执行不可逆操作（如删除集群）而不先获得确认。
- 所有命令在 WSL2 内以普通用户执行，需要 `sudo` 的命令显式标注。

## 环境（本机实测）

| 项目 | 值 |
| :--- | :--- |
| WSL 发行版 / 版本 | openEuler 24.03 LTS-SP4（内核 `6.18.58.1-microsoft-standard-WSL2`），WSL 3.0.5.0 |
| `.wslconfig` | `memory=12GB`、`swap=4GB`、`processors=6`、`swapFile=D:\wsl\swap\swap.vhdx`、`kernelCommandLine=vsyscall=emulate`、`networkingMode=mirrored`、`dnsTunneling=true`、`firewall=true`、`autoProxy=false`、`[general] instanceIdleTimeout=-1` |
| 实际可用内存 | `free -h` 显示 `11Gi`（12GB 配置在 WSL 内换算后约 11.7GiB） |
| 节点数 | 3（`cilium-lab-control-plane`、`cilium-lab-worker`、`cilium-lab-worker2`） |
| Kubernetes 版本 | `kindest/node:v1.32.2`（内置 containerd 2.0.3；节点容器内实际以 systemd 启动 containerd/kubelet） |
| Pod CIDR / Service CIDR | `10.42.0.0/16` / `10.43.0.0/16` |
| CNI | Cilium chart `1.20.6`（`kubeProxyReplacement=true`，完全替代 kube-proxy） |
| StorageClass | Kind v0.27 自动安装 `standard (default)`，provisioner 为 `rancher.io/local-path` |

## 核心约束（实测修订）

1. **内存预算**：`memory=12GB` 是实测可跑完整堆栈的最小值（8GB 下会被原有服务挤爆）。修改 `.wslconfig` 时**只改 `memory`，必须保留 `networkingMode=mirrored`、`swapFile`、`kernelCommandLine` 等原有字段**；修改后需 `wsl --shutdown`，会停掉 WSL 内全部容器与 systemd 服务（本机原有 `cmt-pg18`/`redis-single`/`front-new-nginx-ha1/ha2` 会随 `docker.service` 自启，`car-monit-api/backend` 与 `es9`/`kafka4.4` 也会自启，实验前需临时停掉并稍后恢复）。
2. **内存腾挪（本机实测）**：实验集群实际占用 WSL 内存约 4.6GiB；为留出余量，实验期间临时停掉 `es9`(2.5GiB)、`kafka4.4`(0.4GiB)、`car-monit-api`、`car-monit-backend`(合计 1.2GiB)：
   ```bash
   sudo systemctl stop car-monit-api car-monit-backend
   docker stop es9 kafka4.4
   ```
   保留 `cmt-pg18`、`redis-single`、`front-new-nginx-ha1/ha2` 运行。
3. **Kind 不支持节点级资源配额**：Kind 配置中的 `nodes[].resources` 字段不存在，v0.27.0 严格解码会直接报错 `field resources not found in type v1alpha4.Node`。节点 `Allocatable` 反映 WSL 整机内存（实测控制面 `Allocatable memory: 11419748Ki ≈ 10.9Gi`，并非 3Gi）。资源控制靠“kubeReserved/systemReserved（仅影响调度 Allocatable）+ Pod requests/limits + 总预算 + 监控”。
4. **kubelet 预留字段名**：KubeletConfiguration v1beta1 没有 `reservedSystemResources`，合法字段为 `kubeReserved`、`systemReserved`、`reservedSystemCPUs`、`reservedMemory`、`evictionHard`。
5. **WSL 内核模块前置（关键）**：Cilium 挂载 tc BPF 需要 `sch_ingress`、`cls_bpf`、`act_bpf`。本机 WSL 内核中这三者是模块（`/lib/modules/6.18.58.1-microsoft-standard-WSL2/kernel/net/sched/*.ko` 存在）但默认未加载，且环境没有 `modprobe`（kmod 未安装）。必须：
   ```bash
   sudo dnf install -y kmod
   sudo modprobe sch_ingress cls_bpf act_bpf
   printf 'sch_ingress\ncls_bpf\nact_bpf\n' | sudo tee /etc/modules-load.d/cilium-kind.conf
   ```
   其它已满足项：cgroup2 unified（`0::/non-systemd`）、`/sys/kernel/btf/vmlinux` 存在、`iptables v1.8.9 (legacy)`、SELinux=Disabled、`/etc/wsl.conf` 已 `[boot] systemd=true`（本机 Kind 节点容器内确实运行 systemd）。
6. **镜像拉取前置（关键，本机网络实测）**：
   - `registry-1.docker.io` 直连超时（宿主 Docker 经 `/etc/docker/daemon.json` 的 registry-mirrors 可正常拉取）；
   - `registry.k8s.io` 重定向到 `europe-west2-docker.pkg.dev` 后 TCP 超时（kube-state-metrics 需改走 `k8s.m.daocloud.io`）；
   - `ghcr.io` 偶发 DNS 超时，需重试；
   - **Kind 节点内 containerd 2.0.3 直接拉 docker.io 会卡在 `Pulling image`**（尝试过在 `kind-config.yaml` 写 `[plugins."io.containerd.grpc.v1.cri".registry.mirrors]` 与 `registry.config_path` + `hosts.toml`，CRI 拉取仍不可用；实际可用方案是宿主预拉 + `kind load docker-image`）。
   - 统一方案：**先在宿主 WSL 的 Docker 拉取全部组件镜像，再 `kind load docker-image --name cilium-lab <镜像...>` 导入 3 个节点**。宿主机 Docker 中已配置 docker.io 加速；`registry.k8s.io/*` 拉取失败时改拉 `k8s.m.daocloud.io/<path>` 并 `docker tag` 回原名。
7. **Cilium `k8sServiceHost`**：填控制面节点 IP（`docker inspect` 获取），不要填 `kind-control-plane`（集群名 `cilium-lab` 时容器名是 `cilium-lab-control-plane`；实测 `docker exec cilium-lab-worker getent hosts cilium-lab-control-plane` 能解析，但只返回 IPv6 地址 `fc00:f853:ccd:e793::x`，因此优先用 IP）。
8. **跳过 Karpenter**：Kind 无云节点供应对象，无操作对象，跳过并注明。
9. **Windows 访问 NodePort（mirrored 模式实测偏差）**：`extraPortMappings` 的 30080 在 WSL 内可用（`curl http://localhost:30080/login` → HTTP 200，kind 节点 IP:30080 也可达），但在本机 `networkingMode=mirrored` + `firewall=true` 下 **Windows 侧访问 `localhost:30080` 超时**（WSL 内 `kubectl port-forward` 的端口 Windows 可访问，实测 `port-forward 13000:80` 后 Windows `localhost:13000` 返回 200）。因此 Windows 浏览器访问 Grafana/Argo CD 用 `kubectl port-forward`。

## 分阶段执行计划

### 阶段 0：WSL2 前置配置（在 WSL2 内执行，Windows 侧改 .wslconfig）

#### 0.1 调整并验证 WSL2 内存（Windows 侧）

编辑 `C:\Users\<用户名>\.wslconfig`（**保留原有全部字段**，仅改内存；本机原配置备份在 `runtime-logs/wsl-kind-cilium/wslconfig.backup`）：

```ini
[wsl2]
memory=12GB
swap=4GB
processors=6
swapFile=D:\\wsl\\swap\\swap.vhdx
kernelCommandLine=vsyscall=emulate
networkingMode=mirrored
dnsTunneling=true
firewall=true
autoProxy=false

[general]
instanceIdleTimeout=-1
```

PowerShell 执行 `wsl --shutdown` 后重新进入（会停止 WSL 内全部服务，须先确认），验证：

```bash
free -h      # 实测 Mem: total 11Gi
nproc        # 6
```

#### 0.2 检查 cgroup v2 / systemd / iptables / SELinux

```bash
mount | grep cgroup          # 仅 cgroup2 一行
cat /proc/self/cgroup        # 0::/non-systemd
systemctl --version | head -1
iptables --version           # iptables v1.8.9 (legacy)
getenforce                   # Disabled
ls -l /sys/kernel/btf/vmlinux
```

#### 0.3 安装 kmod 并预加载 Cilium 所需内核模块（sudo）

```bash
sudo dnf install -y kmod
sudo modprobe sch_ingress cls_bpf act_bpf
for m in sch_ingress cls_bpf act_bpf; do [ -e /sys/module/$m ] && echo "$m LOADED"; done
printf 'sch_ingress\ncls_bpf\nact_bpf\n' | sudo tee /etc/modules-load.d/cilium-kind.conf
```

#### 0.4 安装工具（固定版本）

```bash
# kind v0.27.0
curl -sSLo /tmp/kind https://kind.sigs.k8s.io/dl/v0.27.0/kind-linux-amd64 && chmod +x /tmp/kind
sudo mv /tmp/kind /usr/local/bin/kind
kind version    # kind v0.27.0

# cilium CLI v0.20.3（原稿未安装 cilium CLI，导致后续 cilium status 命令不存在）
CILIUM_CLI_VERSION=$(curl -s https://raw.githubusercontent.com/cilium/cilium-cli/main/stable.txt)
curl -sSL --fail -o /tmp/cilium.tar.gz "https://github.com/cilium/cilium-cli/releases/download/${CILIUM_CLI_VERSION}/cilium-linux-amd64.tar.gz"
sudo tar -xzf /tmp/cilium.tar.gz -C /usr/local/bin cilium
cilium version --client

# kubectl / helm 已有：kubectl v1.35.5+k3s1、helm v3.16.3
```

**阶段 0 通过标准**：`free -h` 约 11Gi；`sch_ingress/cls_bpf/act_bpf` 均为 `LOADED`；`kind`、`cilium`、`kubectl`、`helm` 可用；实验期间需停的服务已停，`free -h` 可用内存 ≥ 6Gi。

---

### 阶段 1：创建 Kind 集群

#### 1.1 验证 Kind 会拒绝非法配置（排障留痕）

```yaml
# 错误示例（原稿字段），kind v0.27.0 会报：
# ERROR: failed to create cluster: unable to decode config: yaml: unmarshal errors:
#   line 5: field resources not found in type v1alpha4.Node
nodes:
  - role: control-plane
    resources: { requests: { cpu: "2", memory: "3Gi" } }
```

#### 1.2 实测可用的 `kind-config.yaml`

```yaml
kind: Cluster
apiVersion: kind.x-k8s.io/v1alpha4
nodes:
  - role: control-plane
    kubeadmConfigPatches:
      - |
        kind: KubeletConfiguration
        apiVersion: kubelet.config.k8s.io/v1beta1
        kubeReserved:
          cpu: "100m"
          memory: "256Mi"
        systemReserved:
          cpu: "100m"
          memory: "256Mi"
        evictionHard:
          memory.available: "300Mi"
    extraPortMappings:
      - containerPort: 30080
        hostPort: 30080
        listenAddress: "0.0.0.0"
      - containerPort: 30443
        hostPort: 30443
        listenAddress: "0.0.0.0"
  - role: worker
    kubeadmConfigPatches:
      - |
        kind: KubeletConfiguration
        apiVersion: kubelet.config.k8s.io/v1beta1
        kubeReserved:
          cpu: "100m"
          memory: "128Mi"
        systemReserved:
          cpu: "100m"
          memory: "128Mi"
  - role: worker
    kubeadmConfigPatches:
      - |
        kind: KubeletConfiguration
        apiVersion: kubelet.config.k8s.io/v1beta1
        kubeReserved:
          cpu: "100m"
          memory: "128Mi"
        systemReserved:
          cpu: "100m"
          memory: "128Mi"
networking:
  disableDefaultCNI: true
  kubeProxyMode: "none"
  podSubnet: "10.42.0.0/16"
  serviceSubnet: "10.43.0.0/16"
```

> 说明：不需要在 Kind 配置里写 containerd registry mirror（见核心约束 6）；镜像预加载放在阶段 3 组件部署时做。Kind 节点为容器，默认 `hostPath` 存储，`kind delete cluster` 后数据不保留；v0.27 自动装 local-path-provisioner（`standard` StorageClass），Loki PVC 已验证可 Bound。

#### 1.3 预拉节点镜像并创建集群

```bash
docker pull kindest/node:v1.32.2     # 经宿主 Docker 加速源拉取，实测成功
kind create cluster --name cilium-lab --image kindest/node:v1.32.2 --config kind-config.yaml
kubectl get nodes -o wide            # 3 节点 NotReady（预期，CNI 未装）
kubectl describe node cilium-lab-control-plane | grep -A6 '^Allocatable'
# 实测 kubernetes: v1.32.2，containerd://2.0.3
```

**阶段 1 通过标准**：3 个节点出现且 `NotReady`；`Allocatable memory` 约 10.9Gi（WSL 整机减 kube/system 预留，而非 3Gi）；`docker ps --filter name=cilium-lab` 显示 3 个节点容器 Up。

---

### 阶段 2：安装 Cilium（1.20.6，kube-proxy-free）

```bash
CTRL_IP=$(docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' cilium-lab-control-plane)
echo "control-plane IP=$CTRL_IP"
helm repo add cilium https://helm.cilium.io/ && helm repo update cilium
helm install cilium cilium/cilium --kube-context kind-cilium-lab --version 1.20.6 \
  --namespace kube-system \
  --set kubeProxyReplacement=true \
  --set ipam.operator.clusterPoolIPv4PodCIDRList="10.42.0.0/16" \
  --set k8sServiceHost=$CTRL_IP \
  --set k8sServicePort=6443 \
  --set operator.replicas=1 \
  --set hubble.relay.enabled=false \
  --set hubble.ui.enabled=false
kubectl --context kind-cilium-lab -n kube-system rollout status ds/cilium --timeout=300s
kubectl --context kind-cilium-lab -n kube-system rollout status deployment/cilium-operator --timeout=300s
cilium --context kind-cilium-lab status
kubectl --context kind-cilium-lab get nodes -o wide
```

验证要点（实测输出）：

- `cilium status`：`Cilium: OK`、`Operator: OK`、`Envoy DaemonSet: OK`、`cilium` DS 3/3、`cilium-envoy` DS 3/3、`cilium-operator` 1/1，`Cluster Pods: 25/25 managed by Cilium`；
- `kubectl -n kube-system get cm cilium-config -o jsonpath='{.data.kube-proxy-replacement}'` 输出 `true`；
- `kubectl -n kube-system get ds cilium -o jsonpath='{...KUBERNETES_SERVICE_HOST...}'` 为控制面 IP；
- `kubectl get nodes` 3 个全部 `Ready`。
- 若节点仍 `NotReady`：优先检查阶段 0.3 三个模块是否加载（`/sys/module/sch_ingress` 等）、`cilium-config` 与 agent 日志。

**阶段 2 通过标准**：3 节点 `Ready`；Cilium 全绿；`KubeProxyReplacement: True`。

---

### 阶段 3：分步部署后续 CNCF 组件

**通用镜像预加载步骤（每个组件安装前执行）**：

```bash
# 以 kps 为例：从 helm 渲染结果提取全部镜像（含 hook 与 operator 侧 config-reloader）
helm template <release> <chart> --version <ver> -n <ns> [-f values.yaml] > /tmp/render.yaml
# 提取 image: 字段并 sort -u；对全镜像逐个在宿主 docker 拉取（失败先重试 5 次）
# 若 image 前缀为 registry.k8s.io/ 且直连失败：
alt="k8s.m.daocloud.io/${img#registry.k8s.io/}"
docker pull "$alt" && docker tag "$alt" "$img"
# 全部拉齐后一次性导入 3 个节点
kind load docker-image --name cilium-lab <img1> <img2> ...
```

已实测需预加载的镜像（按组件）：
- Argo CD（quay.io/argoproj/*，manifest 直连拉取，节点直连可用）；
- Kyverno（ghcr.io/kyverno/*，节点直连可用）；
- OTel：`otel/opentelemetry-collector-contrib:0.167.0`（docker.io，必须预加载）；
- kps：`docker.io/grafana/grafana:13.4.1-distroless`、`docker.io/bats/bats:1.14.0`、`ghcr.io/jkroepke/kube-webhook-certgen:1.11.4`、`quay.io/kiwigrid/k8s-sidecar:2.20.1`、`quay.io/prometheus-operator/prometheus-operator:v0.96.0`、`quay.io/prometheus-operator/prometheus-config-reloader:v0.96.0`、`quay.io/prometheus/prometheus:v3.17.0-distroless`、`quay.io/prometheus/node-exporter:v1.13.1-distroless`、`registry.k8s.io/kube-state-metrics/kube-state-metrics:v2.21.0`；
- Loki：`docker.io/grafana/loki:3.6.11`、`docker.io/kiwigrid/k8s-sidecar:2.5.0`；
- KEDA：`ghcr.io/kedacore/keda:2.21.2`、`keda-metrics-apiserver:2.21.2`、`keda-admission-webhooks:2.21.2`。

**部署原则不变**：每个组件部署后等待就绪并做最小验证，再进入下一个。

#### 3.1 Argo CD（v3.6.7）

```bash
kubectl --context kind-cilium-lab create namespace argocd
kubectl --context kind-cilium-lab apply --server-side --force-conflicts -n argocd \
  -f https://raw.githubusercontent.com/argoproj/argo-cd/v3.6.7/manifests/install.yaml
kubectl --context kind-cilium-lab -n argocd wait --for=condition=available deployment/argocd-server --timeout=420s
kubectl --context kind-cilium-lab -n argocd rollout status statefulset/argocd-application-controller --timeout=420s
kubectl --context kind-cilium-lab -n argocd get pods
kubectl --context kind-cilium-lab -n argocd get secret argocd-initial-admin-secret -o jsonpath='{.data.password}' | base64 -d
kubectl --context kind-cilium-lab -n argocd port-forward svc/argocd-server 8080:443
curl -k https://localhost:8080/healthz     # 实测返回 ok
```

实测避坑：

- 不能用普通 `kubectl apply`：Argo CD 3.x 的 `applicationsets.argoproj.io` CRD 注解超过 262144 字节，报 `Too long: may not be more than 262144 bytes`，必须 `--server-side --force-conflicts`；
- 固定 release tag（如 `v3.6.7`），不要用 `stable`（会漂移；本机查最新 stable 为 v3.6.7）；
- 7 个 Pod 全部 Running（application-controller、applicationset-controller、dex-server、notifications-controller、redis、repo-server、server）。

#### 3.2 Kyverno（chart 3.10.0 / Kyverno v1.20.0）

```bash
helm repo add kyverno https://kyverno.github.io/kyverno/ && helm repo update kyverno
helm install kyverno kyverno/kyverno --kube-context kind-cilium-lab --version 3.10.0 \
  -n kyverno --create-namespace
for d in kyverno-admission-controller kyverno-background-controller kyverno-cleanup-controller kyverno-reports-controller; do
  kubectl --context kind-cilium-lab -n kyverno rollout status deployment/$d --timeout=300s
done
```

**实测关键坑**：Kyverno v1.20 已**移除 legacy `kyverno.io/v1 ClusterPolicy` 的执行**，创建会被 admission webhook 拒绝：
`kyverno.io/v1 ClusterPolicy: Kyverno v1.20 removed execution of legacy kyverno.io policy types and no longer accepts create or update requests`。
必须改用 `policies.kyverno.io/v1` 的 `ValidatingPolicy`（CEL 语法）。实测可用示例 `disallow-latest-tag.yaml`：

```yaml
apiVersion: policies.kyverno.io/v1
kind: ValidatingPolicy
metadata:
  name: disallow-latest-tag
spec:
  validationActions:
    - Audit
  matchConstraints:
    resourceRules:
      - apiGroups: [""]
        apiVersions: [v1]
        operations: [CREATE, UPDATE]
        resources: [pods]
  validations:
    - expression: >-
        object.spec.containers.all(c, !c.image.endsWith(':latest'))
      message: "Image tag 'latest' is not allowed."
```

```bash
kubectl --context kind-cilium-lab apply -f disallow-latest-tag.yaml
kubectl --context kind-cilium-lab get validatingpolicy disallow-latest-tag   # 实测 READY=true
kubectl --context kind-cilium-lab run latest-test --image=nginx:latest --dry-run=server -o name  # Audit 模式下允许创建
```

#### 3.3 OpenTelemetry Collector（chart 0.185.1 / app 0.167.0，DaemonSet）

`otel-values.yaml`（**必须显式设置 `image.repository`**，否则 chart 报 `'image.repository' must be set`）：

```yaml
mode: daemonset
image:
  repository: otel/opentelemetry-collector-contrib
presets:
  kubernetesAttributes:
    enabled: true
  kubeletMetrics:
    enabled: true
resources:
  requests:
    cpu: "50m"
    memory: "128Mi"
  limits:
    cpu: "200m"
    memory: "256Mi"
# DaemonSet 默认不调度到 control-plane（NoSchedule taint），加容忍后才覆盖 3 个节点
tolerations:
  - key: node-role.kubernetes.io/control-plane
    operator: Exists
    effect: NoSchedule
```

安装前预加载 `otel/opentelemetry-collector-contrib:0.167.0`，然后：

```bash
helm repo add open-telemetry https://open-telemetry.github.io/opentelemetry-helm-charts && helm repo update open-telemetry
helm install otel-collector open-telemetry/opentelemetry-collector --kube-context kind-cilium-lab \
  --version 0.185.1 -n monitoring --create-namespace -f otel-values.yaml
kubectl --context kind-cilium-lab -n monitoring rollout status ds/otel-collector-opentelemetry-collector-agent --timeout=300s
kubectl --context kind-cilium-lab -n monitoring get ds otel-collector-opentelemetry-collector-agent
kubectl --context kind-cilium-lab -n monitoring get pods -l component=agent-collector -o wide
```

实测要点：
- 实际 DaemonSet 名是 **`otel-collector-opentelemetry-collector-agent`**（原稿 `otel-collector-agent` 不对）；
- Pod 标签是 `component=agent-collector`（原稿 `app.kubernetes.io/component=agent` 查不到）；
- 不加 control-plane tolerations 时只有 2 个 Pod（2 个 worker）；加后实测 **3/3 READY**。

#### 3.4 Prometheus + Grafana（kube-prometheus-stack 97.2.0 / operator v0.96.0）

`kps-values.yaml`（实测可用，含 Grafana 13 避坑）：

```yaml
alertmanager:
  enabled: false
prometheus:
  prometheusSpec:
    retention: 6h
    resources:
      requests:
        cpu: "100m"
        memory: "256Mi"
      limits:
        cpu: "500m"
        memory: "768Mi"
    serviceMonitorSelectorNilUsesHelmValues: false
    podMonitorSelectorNilUsesHelmValues: false
grafana:
  service:
    type: NodePort
    nodePort: 30080
  resources:
    requests:
      cpu: "200m"
      memory: "256Mi"
    limits:
      cpu: "1000m"
      memory: "768Mi"
  adminPassword: "kind-lab-admin"
  # NOTE: Grafana 13.4.1 默认后台从 grafana.com 下载预装插件，本机访问超时会导致启动慢、liveness 重启；
  # 关闭预装插件下载并放宽探针
  env:
    GF_PLUGINS_PREINSTALL_DISABLED: "true"
  livenessProbe:
    initialDelaySeconds: 120
    timeoutSeconds: 10
    failureThreshold: 12
  readinessProbe:
    timeoutSeconds: 10
    failureThreshold: 6
```

步骤：

```bash
helm repo add prometheus-community https://prometheus-community.github.io/helm-charts && helm repo update prometheus-community
# 先按阶段 3 通用步骤预拉并 kind load 上述 kps 镜像
helm pull prometheus-community/kube-prometheus-stack --version 97.2.0 -d /tmp   # 502 时重试
helm install kps /tmp/kube-prometheus-stack-97.2.0.tgz --kube-context kind-cilium-lab \
  --version 97.2.0 -n monitoring -f kps-values.yaml --timeout 12m
for d in kps-kube-prometheus-stack-operator kps-grafana kps-kube-state-metrics; do
  kubectl --context kind-cilium-lab -n monitoring rollout status deployment/$d --timeout=420s
done
kubectl --context kind-cilium-lab -n monitoring rollout status ds/kps-prometheus-node-exporter --timeout=300s
kubectl --context kind-cilium-lab -n monitoring rollout status statefulset/prometheus-kps-kube-prometheus-stack-prometheus --timeout=420s
```

验收（实测）：

```bash
kubectl --context kind-cilium-lab -n monitoring get pods -o wide
# 期望：kps-grafana 3/3 Running、operator 1/1、kube-state-metrics 1/1、
#       kps-prometheus-node-exporter 3 个 Pod、prometheus-kps-kube-prometheus-stack-prometheus-0 2/2 Running
curl -sS -m 10 -o /dev/null -w '%{http_code}\n' http://localhost:30080/login   # WSL 内：200
kubectl --context kind-cilium-lab -n monitoring port-forward svc/prometheus-operated 9090:9090 &
curl -sS http://localhost:9090/-/ready                                        # Prometheus Server is Ready.
curl -sS 'http://localhost:9090/api/v1/query?query=count(up==1)'              # 实测 20
```

实测避坑：
- Grafana 13.4.1 默认 200m CPU/256Mi 内存 + 插件下载访问 grafana.com 超时会导致 liveness 重启循环、Deployment 等待超时；按上面 values 调整后 3/3 就绪；
- kps 安装过程有 pre-install hook Job（`kps-kube-prometheus-stack-admission-create`，镜像 `ghcr.io/jkroepke/kube-webhook-certgen:1.11.4`），节点直拉会卡住，必须提前 kind load；
- `kube-state-metrics:v2.21.0` 从 `registry.k8s.io` 重定向到 pkg.dev 超时，需 `k8s.m.daocloud.io` 镜像回退；
- **Windows 访问**：本机 mirrored 模式下 Windows 浏览器无法直接访问 `localhost:30080`（实测超时），需用 `kubectl -n monitoring port-forward svc/kps-grafana 3000:80`（实测 Windows `localhost:13000` 类端口返回 200）。Grafana 登录 `admin / kind-lab-admin`。

#### 3.5 Loki（chart 7.8.0 / app 3.6.21，SingleBinary）

`loki-values.yaml`（实测可用）：

```yaml
deploymentMode: SingleBinary
singleBinary:
  replicas: 1
  # 持久化必须开启：关闭时 chart 不挂卷，容器内 mkdir /var/loki 报 read-only file system
  persistence:
    enabled: true
    size: 5Gi
read:
  replicas: 0
write:
  replicas: 0
backend:
  replicas: 0
test:
  enabled: false
lokiCanary:
  enabled: false
chunksCache:
  enabled: false
resultsCache:
  enabled: false
gateway:
  enabled: false
loki:
  auth_enabled: false
  # chart 7.x 强制要求 schema_config；实验环境使用内置测试 schema
  useTestSchema: true
  storage:
    type: filesystem
  commonConfig:
    replication_factor: 1
  resources:
    requests:
      cpu: "50m"
      memory: "128Mi"
    limits:
      cpu: "300m"
      memory: "384Mi"
```

```bash
helm repo add grafana https://grafana.github.io/helm-charts && helm repo update grafana
# 预拉并 kind load：docker.io/grafana/loki:3.6.11、docker.io/kiwigrid/k8s-sidecar:2.5.0
helm install loki grafana/loki --version 7.8.0 --kube-context kind-cilium-lab \
  -n monitoring -f loki-values.yaml
kubectl --context kind-cilium-lab -n monitoring rollout status statefulset/loki --timeout=300s
kubectl --context kind-cilium-lab -n monitoring port-forward svc/loki 3100:3100 &
curl -sS http://localhost:3100/ready     # ready
```

实测避坑：
- chart 7.8.0 的校验：`lokiCanary.enabled=false` 时必须 `test.enabled=false`；默认 SimpleScalable 的 `read/write/backend` 各 3 副本，必须显式归零；缺少 `schema_config` 会报错，实验环境用 `loki.useTestSchema=true`；
- `singleBinary.persistence.enabled=false` 时容器内 `/var/loki` 只读报错，必须开启 PVC（Kind v0.27 自带 `standard` local-path StorageClass，实测 `storage-loki-0` 5Gi `Bound`）；
- 渲染出的工作负载是 **StatefulSet `loki`**，不是 Deployment，等待命令应为 `rollout status statefulset/loki`；
- Grafana 添加 Loki 数据源 URL `http://loki.monitoring.svc.cluster.local:3100`（本机已通过 Grafana API 验证创建成功，也可在 UI 中添加）。

#### 3.6 KEDA（2.21.2）

```bash
helm repo add kedacore https://kedacore.github.io/charts && helm repo update kedacore
# 预拉并 kind load：ghcr.io/kedacore/keda:2.21.2、keda-metrics-apiserver:2.21.2、keda-admission-webhooks:2.21.2
helm install keda kedacore/keda --version 2.21.2 --kube-context kind-cilium-lab -n keda --create-namespace
for d in keda-operator keda-operator-metrics-apiserver keda-admission-webhooks; do
  kubectl --context kind-cilium-lab -n keda rollout status deployment/$d --timeout=300s
done
kubectl --context kind-cilium-lab -n keda get pods
kubectl --context kind-cilium-lab get crd scaledobjects.keda.sh
kubectl --context kind-cilium-lab get scaledobjects
```

**局限说明**：KEDA 控制面就绪、`scaledobjects.keda.sh` CRD 可用，但完整弹性行为需要外部事件源；本实验未搭建外部 scaler 事件源，报告注明“KEDA 控制面就绪，端到端弹性未验证”。

---

## 最终验证与输出（本机实测结果）

1. `kubectl get nodes -o wide`：3 节点 `Ready`（`cilium-lab-control-plane` `172.19.0.4`、`cilium-lab-worker` `172.19.0.3`、`cilium-lab-worker2` `172.19.0.2`，v1.32.2，containerd 2.0.3）。
2. `cilium status`：`Cilium: OK`、`Operator: OK`、`Envoy DaemonSet: OK`，`Cluster Pods: 25/25 managed by Cilium`；`kube-proxy-replacement: "true"`。
3. 已部署组件清单：

   | 组件 | 命名空间 | 版本 / 模式 |
   | :--- | :--- | :--- |
   | Argo CD | argocd | v3.6.7 manifest（server-side apply），7 Pod Running |
   | Kyverno | kyverno | chart 3.10.0 / v1.20.0，4 Deployment，ValidatingPolicy `disallow-latest-tag` READY |
   | OTel Collector | monitoring | chart 0.185.1 / 0.167.0，DaemonSet 3/3（含 control-plane 容忍） |
   | Prometheus | monitoring | kube-prometheus-stack 97.2.0，operator v0.96.0，单实例 6h 保留，`count(up==1)=20` |
   | Grafana | monitoring | chart 97.2.0，Grafana 13.4.1-distroless，NodePort 30080（WSL 内 200）+ port-forward 供 Windows 访问 |
   | Loki | monitoring | chart 7.8.0 / 3.6.21（镜像 3.6.11），SingleBinary StatefulSet 1/1，PVC 5Gi Bound，`/ready` = ready |
   | KEDA | keda | chart 2.21.2，operator/metrics-apiserver/admission-webhooks 3 个 Deployment Ready |
4. 资源：全组件就绪时 WSL `free -h` 约 `4.6Gi used / 11Gi total`（已临时停止 es9/kafka4.4/car-monit-api/car-monit-backend）。
5. 实际偏离计划的点：
   - Kind 不支持 `nodes[].resources`，改用 `kubeReserved/systemReserved` + Pod limits；
   - WSL 需先安装 kmod 并预加载 `sch_ingress/cls_bpf/act_bpf`；
   - Kind 节点内 containerd 2.0 直拉 docker.io/registry.k8s.io/ghcr 不可靠，统一改为宿主 Docker 预拉（docker.io 加速、k8s 走 DaoCloud 镜像回退）+ `kind load docker-image`；
   - Cilium `k8sServiceHost` 用控制面容器 IP；
   - Argo CD 需 server-side apply；Kyverno 需 ValidatingPolicy；OTel 需 `image.repository` 与 control-plane 容忍；kps 需 Grafana 插件下载关闭与更宽松资源/探针；Loki 需 chart 7.x 的 SingleBinary 修正与 PVC；
   - Windows 在 mirrored 模式下访问 `localhost:30080` 超时，改走 WSL 内 `kubectl port-forward`（实测 Windows 可访问）。
6. 跳过 Karpenter 的原因：Kind 环境没有云节点供应对象，Karpenter 核心能力（动态供应节点）无操作对象。
7. 持久化说明：Kind 节点容器为 `hostPath`/local-path，默认持久化不保证 Pod 重建后保留；Loki 使用 local-path PVC（节点容器删除后丢失）。
8. 一条下一步建议：用 Argo CD 部署一个示例应用（如 `guestbook`），验证 GitOps 闭环——这是从“组件堆叠”走向“声明式运维”的关键一步。
9. 实验结束后恢复被停服务：
   ```bash
   docker start es9 kafka4.4
   sudo systemctl start car-monit-api car-monit-backend
   # 如不再需要集群：kind delete cluster --name cilium-lab
   ```

## 与原始 K3s 文档的关键差异说明

| 维度 | 原 K3s 文档 | Kind 版调整（本机实测） |
| :--- | :--- | :--- |
| **节点供给** | `yum install k3s` + `k3s-install.sh` | `kind create cluster --config`，节点为 Docker 容器 |
| **禁用默认 CNI** | `--flannel-backend=none --disable-network-policy` | `networking.disableDefaultCNI: true` |
| **禁用 kube-proxy** | `--disable-kube-proxy` | `networking.kubeProxyMode: "none"` |
| **Cilium `k8sServiceHost`** | node-1 的稳定 IP | 控制面容器 IP（`docker inspect`），`cilium-lab-control-plane` |
| **openEuler 前置** | SELinux、iptables legacy、firewalld | WSL 内 `iptables` 已是 legacy、SELinux Disabled；但**仍需安装 kmod 并预加载 tc/BPF 模块** |
| **WSL2 前置** | 不涉及 | `.wslconfig` 调 `memory=12GB`（保留其余字段），`wsl --shutdown` 前先停服务；WSL 内需停内存大户服务 |
| **镜像拉取** | 节点直连 registry | 节点 containerd 2.0 直拉受限，统一宿主 `docker pull` + `kind load docker-image` |
| **持久化** | 原生节点文件系统 | Kind v0.27 自带 local-path `standard` StorageClass；节点容器重建会丢数据 |
| **NodePort 暴露** | 节点 IP 直接可达 | `extraPortMappings` 在 WSL 内可达；Windows 侧在 mirrored 模式下需用 `kubectl port-forward` |
| **Karpenter** | 跳过 | 跳过（原因相同：无云节点供应对象） |

**最后需要明确的一点**：Kind 的定位是**高保真测试和学习环境**，不是生产环境的替代品。这份文档能让你在 WSL2 中完整走通 **“Cilium 接管网络 → 策略准入 → 可观测性闭环 → 事件驱动弹性”** 的学习链路，组件行为和 API 交互与原生 Kubernetes 一致；但涉及**负载均衡、持久化存储、多控制面高可用**的结论，不能从 Kind 外推到生产环境。
