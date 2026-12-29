#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description 修复 openGauss 7.0.0 镜像 entrypoint.sh 中 keep_loop 每轮重复 source .bashrc
#              导致 PATH/LD_LIBRARY_PATH 无限膨胀（最终 exec E2BIG，sleep 失败形成 100% CPU 忙循环）的问题。
# @author DeepSeek-V4.1-Flash
# @date 2026-12-16 14:30:00
# @usage python3 og7-entrypoint-patch.py <in.sh> <out.sh>
# @dependencies python3

import sys


def replace_once(text: str, old: str, new: str, label: str) -> str:
    count = text.count(old)
    if count != 1:
        raise SystemExit(f"[FAIL] {label}: expected 1 match, got {count}")
    return text.replace(old, new)


def main() -> None:
    if len(sys.argv) != 3:
        raise SystemExit("usage: og7-entrypoint-patch.py <in.sh> <out.sh>")
    src, dst = sys.argv[1], sys.argv[2]
    with open(src, "r", encoding="utf-8", newline="") as f:
        text = f.read()

    # 兼容源文件可能是 LF 或 CRLF
    nl = "\r\n" if "\r\n" in text else "\n"

    old1 = (
        "function start_instance_loop() {" + nl
        + "                source ${ENVFILE}" + nl + nl
    )
    new1 = (
        "function start_instance_loop() {" + nl
        + "                # NOTE: 环境变量由 keep_loop 入口统一 source 一次；此处重复 source 会让 .bashrc" + nl
        + "                # 中追加式 export PATH/LD_LIBRARY_PATH 无限增长，最终触发 exec E2BIG 与忙循环。" + nl + nl
    )
    text = replace_once(text, old1, new1, "start_instance_loop source removal")

    old2 = (
        "                if [ \"${monitor_proc}\" == \"\" ]; then" + nl
        + "                        source ${ENVFILE}" + nl
        + "                        nohup $GAUSSHOME/bin/om_monitor -L $GAUSSLOG/cm/om_monitor &" + nl
        + "                fi" + nl
    )
    new2 = (
        "                if [ \"${monitor_proc}\" == \"\" ]; then" + nl
        + "                        nohup $GAUSSHOME/bin/om_monitor -L $GAUSSLOG/cm/om_monitor &" + nl
        + "                fi" + nl
    )
    text = replace_once(text, old2, new2, "start_monitor_dead_loop source removal")

    old3 = (
        "function keep_loop() {" + nl
        + "        i=1" + nl
        + "        while ((i > 0)); do" + nl
        + "                if [ -f \"${cluster_maintain_file}\" ]; then" + nl
        + "                        echo \"cluster maintain file ${cluster_maintain_file} exist, skip loop.\"" + nl
        + "                        sleep 60" + nl
        + "                        continue" + nl
        + "                fi" + nl
        + "                source ${ENVFILE}" + nl
        + "                if [ $SINGLE_MODE -eq 1 ]; then" + nl
    )
    new3 = (
        "function keep_loop() {" + nl
        + "        # NOTE: 仅在循环外加载一次 ENVFILE，避免每轮 source 追加 PATH/LD_LIBRARY_PATH。" + nl
        + "        source ${ENVFILE}" + nl
        + "        i=1" + nl
        + "        while ((i > 0)); do" + nl
        + "                if [ -f \"${cluster_maintain_file}\" ]; then" + nl
        + "                        echo \"cluster maintain file ${cluster_maintain_file} exist, skip loop.\"" + nl
        + "                        sleep 60" + nl
        + "                        continue" + nl
        + "                fi" + nl
        + "                if [ $SINGLE_MODE -eq 1 ]; then" + nl
    )
    text = replace_once(text, old3, new3, "keep_loop source hoist")

    with open(dst, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print(f"[OK] patched -> {dst}")


if __name__ == "__main__":
    main()
