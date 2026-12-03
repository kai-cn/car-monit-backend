#!/usr/bin/env bash
# @description 在 WSL 中安装并配置 GitHub CLI（gh），复用已有 gh_cred.py 缓存的 token 完成认证。
#              处理 WSL 镜像网络下的 DNS 污染：github.com / api.github.com /
#              release-assets.githubusercontent.com 分别固化到实测可用 IP。
# @author Tencent Hunyuan Hy
# @date 2026-12-03 22:05:00
# @usage bash runtime-logs/install-gh-wsl.sh [版本号，默认 2.106.0]
# @dependencies sudo、curl、tar；runtime-logs/gh_cred.py（提供 token）
# @sideEffect 安装 /usr/local/bin/gh，写 /home/dev/.config/gh/hosts.yml（权限 600），
#             追加 /etc/hosts 中的 GitHub IP 条目（先备份）。
set -euo pipefail

VER="${1:-2.106.0}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
echo "=== 安装 gh ${VER} ==="

echo '[1/5] 固化 GitHub DNS（镜像网络下域名被污染到 127.0.0.1）'
sudo cp /etc/hosts "/etc/hosts.bak-gh-$(date +%Y%m%d%H%M%S)"
for entry in \
  'github.com 20.205.243.166' \
  'api.github.com 20.205.243.168' \
  'codeload.github.com 20.205.243.166' \
  'release-assets.githubusercontent.com 185.199.108.133' \
  'objects.githubusercontent.com 185.199.108.133'; do
  set -- $entry
  name="$1"; ip="$2"
  if ! grep -q "^${ip} ${name}$" /etc/hosts; then
    echo "${ip} ${name}" | sudo tee -a /etc/hosts >/dev/null
  fi
done
getent hosts github.com api.github.com | head -2

echo '[2/5] 下载 Linux 二进制'
cd /tmp
env -u HTTP_PROXY -u HTTPS_PROXY -u http_proxy -u https_proxy \
  curl -sSL --max-time 180 \
  --resolve github.com:443:20.205.243.166 \
  -o "/tmp/gh-${VER}.tar.gz" \
  "https://github.com/cli/cli/releases/download/v${VER}/gh_${VER}_linux_amd64.tar.gz"

echo '[3/5] 安装'
tar -xzf "/tmp/gh-${VER}.tar.gz"
sudo install -m 755 "/tmp/gh_${VER}_linux_amd64/bin/gh" /usr/local/bin/gh
gh --version | head -1

echo '[4/5] 写入认证（复用 gh_cred.py 缓存 token）'
mkdir -p /home/dev/.config/gh
TOKEN=$(python3 -c "import sys; sys.path.insert(0,'${HERE}'); from gh_cred import get_token; print(get_token())")
cat > /home/dev/.config/gh/hosts.yml <<EOF
github.com:
    oauth_token: ${TOKEN}
    user: kai-cn
    git_protocol: https
EOF
chmod 600 /home/dev/.config/gh/hosts.yml

echo '[5/5] 验证'
env -u HTTP_PROXY -u HTTPS_PROXY -u http_proxy -u https_proxy gh auth status 2>&1 | head -8
env -u HTTP_PROXY -u HTTPS_PROXY -u http_proxy -u https_proxy gh api user --jq .login

rm -rf "/tmp/gh-${VER}.tar.gz" "/tmp/gh_${VER}_linux_amd64"
echo '[done] gh 安装配置完成'
