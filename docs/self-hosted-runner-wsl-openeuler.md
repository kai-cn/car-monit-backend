# 自托管 runner（WSL openEuler）接入说明

> 现状：**只准备，不注册**。当前所有 CI 仍跑在 GitHub 托管 runner（`ubuntu-latest` + `openeuler/openeuler:24.03-lts` 容器）。

## 1. 标签约定

| 标签 | 含义 |
|---|---|
| `self-hosted` | GitHub 必需 |
| `linux` | OS |
| `x64` | 架构（不是 `arm64`） |
| `wsl` | 跑在 WSL2 里 |
| `openeuler` | 发行版 |

引用方式：`runs-on: [self-hosted, linux, x64, wsl, openeuler]`

## 2. WSL2 + openEuler 前置

1. 安装发行版：`wsl --install -d openEuler`（或导入官方 rootfs）。
2. **启用 systemd**（单机 CD 的 `install.sh` 依赖它）：

```ini
# /etc/wsl.conf
[boot]
systemd=true
```

```powershell
wsl --shutdown   # 在 Windows 侧执行，然后重开
```

3. 校验：`systemctl is-system-running` 应返回 `running` 或 `degraded`（不是报错）。

## 3. 预装工具清单

```bash
sudo dnf install -y git curl tar gzip unzip jq \
  gcc gcc-c++ make \
  openssl-devel libffi-devel bzip2-devel zlib-devel xz-devel sqlite-devel \
  java-1.8.0-openjdk-devel \
  libicu
```

按需补装（与流水线保持一致）：

> **2026-11-26 本机 WSL（`openEuler-24.03-LTS-SP4`）语言环境已更新**：
> Go 1.27.4、Rust 最新 stable（rustup）、Python 3.15（uv 管理）已成为本机默认。
> 旧的 Go 1.24.x / 系统 Rust / 源码编译 Python 3.12 不再作为本机默认工具链。
> 项目版本已同步：`car-monit-go/go.mod` 为 `go 1.27` + `toolchain go1.27.4`，
> `car-monit-rust/rust-toolchain.toml` 为 `1.100.0`，与本机全局工具链一致。

| 工具 | 本机版本（2026-11-26） | 安装方式 / 关键环境变量 |
|---|---|---|
| Go | 1.27.4 | `sudo tar -C /usr/local -xzf /home/dev/go1.27.4.linux-amd64.tar.gz`；`GOROOT=/usr/local/go`、`GOPATH=/home/dev/go`（保留原有 `pkg/mod` 缓存）、`PATH=$GOROOT/bin:$GOPATH/bin:$PATH` |
| Rust | latest stable = 1.100.0（rustup） | 删除旧 Rust 后安装 rustup 并 `rustup default stable`（profile minimal + rustfmt/clippy）；`CARGO_HOME=$HOME/.cargo`、`RUSTUP_HOME=$HOME/.rustup`、`PATH=$CARGO_HOME/bin:$PATH` |
| Python | 3.15.2（uv 管理） | 最初以 root 安装，2026-11-27 迁移到 dev：`uv`/`uvx` 在 `/home/dev/.local/bin`，解释器在 `/home/dev/.local/share/uv/python/cpython-3.15.2-linux-x86_64-gnu/bin/python3.15`（短名软链已修正为相对路径，不再指向 `/root`）；用 `uv venv` 建隔离环境，不再源码编译 |
| Docker | 可选 | 跑 `cd.yml` 的 buildx 需要；否则把镜像构建留给托管 runner |
| kubectl | 可选 | 仅在自托管上做 K8s 部署时需要 |

### 3.1 本机编译内存约束

- 主机物理内存约 15.3 GB，`.wslconfig` 设 `memory=10GB` / `processors=8`。
- 直接裸跑 `go build` / `cargo build` 会按 8 核起并行编译器，瞬时内存可把 WSL2 虚拟机顶爆并被
  Windows 宿主回收（表现为"一编译 WSL 就重启"）。
- 统一用 `scripts/build-wsl-caged.sh` 编译：`systemd-run --scope` 把单路编译关进
  `MemoryMax=10G` / `TasksMax=512` 的 cgroup，`-p User=dev` 保证复用 dev 的模块缓存；
  超限只会杀编译进程，不会拖垮整个 WSL。线程上限不能设太小（如 16 会让 Go 编译器
  `newosproc` 报 EAGAIN panic）。

```bash
bash scripts/build-wsl-caged.sh go      # 仅 Go
bash scripts/build-wsl-caged.sh rust    # 仅 Rust
bash scripts/build-wsl-caged.sh all     # 两者（默认）
```

版本校验：

```bash
go version                 # go1.27.4 linux/amd64
rustup show                # default toolchain: stable 1.100.0（项目目录内同为 1.100.0）
uv python list             # 含 cpython-3.15.2
uv python find 3.15        # 3.15 解释器路径
```

### 3.2 Python 3.15.2 项目验证（2026-11-28）

本地与云端已统一到 Python 3.15.2：

- 本地：`uv venv --clear --python <3.15.2>` + `uv pip install -r requirements.txt`，
  统一用 `car-monit-py/scripts/verify-py3152.sh` 复现（脚本幂等，退出码 0）
- 云端：`ci.yml` 从源码编译 3.15.2（dnf 加 `libjpeg-devel`）；其余 workflow 的
  `actions/setup-python` 与 `car-monit-py/Dockerfile` 同步为 3.15.2
- 依赖调整（3.15 兼容）：`orjson 3.10.13 → 3.13.0`、`Pillow 11.1.0 → 13.0.0`、
  `pydantic 2.10.4 → 2.14.4`、`pydantic-settings 2.7.0 → 2.16.3`；
  `requires-python` 改为 `>=3.15.2`
- 实测：`compileall` 通过、`3691 passed / 1 skipped`、wheel + sdist 构建成功
- 告警：pydantic 2.14 对 `Field(validation_alias=...)` 产生大量
  `UnsupportedFieldAttributeWarning`，不影响结果，待单独治理

## 4. 注册 runner

```bash
# 1) 取注册 token（在 GitHub 仓库 Settings → Actions → Runners → New self-hosted runner 页面）
#    或：gh api -X POST repos/kai-cn/car-monit-backend/actions/runners/registration-token --jq .token

# 2) 下载并解包
mkdir -p ~/actions-runner && cd ~/actions-runner
curl -fsSLO https://github.com/actions/runner/releases/latest/download/actions-runner-linux-x64.tar.gz
tar -xzf actions-runner-linux-x64.tar.gz

# 3) 配置（标签一次写全）
./config.sh \
  --url https://github.com/kai-cn/car-monit-backend \
  --token <REGISTRATION_TOKEN> \
  --name wsl-openeuler-x64 \
  --labels self-hosted,linux,x64,wsl,openeuler \
  --work _work \
  --unattended

# 4) 前台试跑（先确认能接活）
./run.sh
```

注册成功后：`gh api repos/kai-cn/car-monit-backend/actions/runners --jq '.runners[] | [.name,.status,.labels[].name] | @tsv'`

## 5. 常驻与自启（WSL 特有）

WSL **不随 Windows 启动**，重启后 runner 会离线。

- **手动**：`wsl -d openEuler -u <user> -- bash -lc 'cd ~/actions-runner && ./run.sh'`
- **systemd 服务**（推荐，需 WSL 已启用 systemd）：

```ini
# /etc/systemd/system/gha-runner.service
[Unit]
Description=GitHub Actions Runner (wsl openeuler)
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=<your-user>
WorkingDirectory=/home/<your-user>/actions-runner
ExecStart=/home/<your-user>/actions-runner/run.sh
Restart=always
RestartSec=10

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload && sudo systemctl enable --now gha-runner
```

- **Windows 侧计划任务**（WSL 不自启时的兜底）：登录时执行
  `wsl.exe -d openEuler -u <user> -- bash -lc "sudo systemctl start gha-runner"`

> 注意：WSL 关闭后 systemd 一并停止，`Restart=always` 只在 WSL 内部有效。

## 6. WSL2 网络限制

- **入站默认不可达**：宿主访问用 `localhost`；局域网/公网访问需在 Windows 上做
  `netsh interface portproxy add v4tov4 listenport=9989 listenaddress=0.0.0.0 connectport=9989 connectaddress=<WSL IP>`，
  并且 WSL IP 每次重启会变（用 `wsl hostname -I` 取）。
- 出站正常，但 `docker`/`dnf` 走代理时要在 WSL 内单独配置。

## 7. 哪些 job 适合放自托管

| job | 建议 | 原因 |
|---|---|---|
| `cd-standalone` 的 `build` | 可以 | 与托管 runner 等价，但私有仓库 Actions 分钟数可省 |
| `cd-standalone` 的 `verify` | 可以（真正贴目标机） | 能验证 systemd unit 在欧拉上的实际行为 |
| `ci` 的 java/go/rust/py | 暂不放 | 容器化已覆盖欧拉；自托管只有 1 台，会成为串行瓶颈 |
| `ci` 的 `cpp` | **不能** | 需要 Windows + MSVC |
| `cd` 的 image-* | 需要 Docker | WSL 内需自行装 Docker 并确认 buildx 可用 |
| `deploy`（K8s） | 可以 | 需要 `kubectl` 与 `secrets.KUBE_CONFIG` |

## 8. 切换方式（托管 → 自托管）

把对应 job 的 `runs-on` 换掉即可，其余不变：

```yaml
# 托管（现状）
runs-on: ubuntu-latest
container:
  image: openeuler/openeuler:24.03-lts

# 自托管（WSL openEuler）
runs-on: [self-hosted, linux, x64, wsl, openeuler]
# 注意：自托管上不要再写 container:，否则等于容器套容器，且 systemd 不可用
```

同时删掉"安装 JDK/Go/Rust/Python"的步骤（预装清单已覆盖），否则会重复安装。

## 9. Windows 26H2 + WSL 镜像网络（2026-11-30）

Windows 26H2 启用 WSL `networkingMode=mirrored` 后，网络行为与 NAT 模式不同：

- **Java 进程监听 `0.0.0.0` 的端口直接镜像到 Windows localhost**（9989/9902/6379 可直接访问）。
- **Docker bridge 容器的 docker-proxy 绑定在 `172.18.0.1`（非 localhost），不会镜像到 Windows**，
  因此 MySQL/GaussDB/Kafka/ES 的 `3307/5432/9092/9200` 在 Windows 侧连不上。

  **推荐方案：数据库容器改用 `--network host`**（`runtime-logs/wsl-recreate-db-hostnet.sh`）。
  容器共享 WSL 网络命名空间，直接监听 `0.0.0.0:3307/5432`，镜像网络下 Windows
  `127.0.0.1:3307`（MySQL）与 `127.0.0.1:5432`（GaussDB）立即可达，客户端无需改端口。
  数据目录是 bind mount（`/srv/mysql_wsl/data`、`/data/opengauss`），重建容器不丢数据。

  备选方案：`runtime-logs/wsl-expose-ports-to-windows.sh` 用 socat 转发到新端口：

  | Windows 端口 | 目标 |
  |---|---|
  | 13307 | MySQL 8.0 |
  | 15433 | GaussDB |
  | 19092 | Kafka |
  | 19200 | Elasticsearch |

  socat 转发在 WSL 重启后失效，host 网络容器随 Docker 自启更稳定。

- **stream++/VPN 代理做 TLS 中间人**：WSL 缺其 CA 会让 `git`/`curl` 报
  `SSL certificate problem`。`.wslconfig` 设 `autoProxy=false`，并在仓库 `.git/config`
  设 `http.proxy=''` / `https.proxy=''` 覆盖环境变量代理，git 走直连即可。
- **长命令会触发 WSL 会话终止**（非 OOM）：用 `runtime-logs/wsl-start-all-services.sh`
  后台启动所有服务，配合 `wsl-quick-check.sh` / `wsl-smoke-services.sh` 做短检查。
- `autoMemoryReclaim` 在镜像网络下可能导致 Docker 容器被回收，已从 `.wslconfig` 移除。
