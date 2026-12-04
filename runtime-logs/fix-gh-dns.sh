#!/usr/bin/env bash
# @description 修复 WSL 重启后 GitHub DNS 被污染为 127.0.0.1 导致 gh/git TLS 证书验证失败的问题。
#              实测 github.com/api.github.com 需分别指向不同 IP 才能同时工作：
#              github.com=20.205.243.166（git smart HTTP / 网页）、
#              api.github.com=20.205.243.168（REST API / gh CLI）。
# @author Tencent Hunyuan Hy
# @date 2026-12-04 10:30:00
# @usage sudo bash runtime-logs/fix-gh-dns.sh
# @dependencies sudo；/etc/hosts 可写
# @sideEffect 追加/修正 /etc/hosts 中的 GitHub IP 映射（先备份）。
set -euo pipefail

echo '[1/3] 备份 /etc/hosts'
sudo cp /etc/hosts "/etc/hosts.bak-gh-dns-$(date +%Y%m%d%H%M%S)"

echo '[2/3] 修正 GitHub IP 映射'
# 先清除旧的污染/失效条目，再写入正确的
sudo sed -i '/github\.com/d' /etc/hosts
sudo tee -a /etc/hosts >/dev/null <<'EOF'
# GitHub DNS fix (WSL mirrored network, 2026-12-04)
20.205.243.166 github.com
20.205.243.168 api.github.com
20.205.243.166 codeload.github.com
185.199.108.133 release-assets.githubusercontent.com
185.199.108.133 objects.githubusercontent.com
EOF
getent hosts github.com api.github.com | head -3

echo '[3/3] 验证 gh 认证'
timeout 30 gh auth status 2>&1 | head -8
echo '[done] 如 gh auth status 显示 Logged in 即可正常使用'
