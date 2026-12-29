#!/usr/bin/env bash
# @description 兼容入口：转调 build-api-jdk21.sh（在 WSL 本地 ext4 构建并部署 API jar）。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:25:00
# @usage bash build-api.sh
# @dependencies JDK 21、Maven、rsync
# @sideEffect 同 build-api-jdk21.sh
set -euo pipefail
DIR="$(cd "$(dirname "$0")" && pwd)"
exec bash "$DIR/build-api-jdk21.sh"
