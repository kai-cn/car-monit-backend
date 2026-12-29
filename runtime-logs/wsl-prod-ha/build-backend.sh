#!/usr/bin/env bash
# @description 兼容入口：转调 backend-boot4-jdk21/build-backend-jdk21.sh（在 WSL 本地 ext4 构建并部署）。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha/build-backend.sh
# @dependencies JDK 21、Maven、rsync
# @sideEffect 同 build-backend-jdk21.sh
set -euo pipefail
DIR="$(cd "$(dirname "$0")" && pwd)"
exec bash "$DIR/../backend-boot4-jdk21/build-backend-jdk21.sh" --skip-tests
