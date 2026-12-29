#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description 为 wsl-services compose 的 og7 服务挂载修补后的 entrypoint.sh，保证容器重建后修复仍生效。
# @author DeepSeek-V4.1-Flash
# @date 2026-12-16 14:35:00
# @usage python3 og7-compose-patch.py <docker-compose.yml>
# @dependencies python3

import sys

TARGET = "      - /srv/opengauss7/config/bashrc:/home/omm/.bashrc:ro\n"
INSERT = (
    TARGET
    + "      # NOTE: 覆盖镜像内 entrypoint.sh（修复 keep_loop 重复 source .bashrc 导致 PATH 膨胀/CPU 100%）\n"
    + "      - /srv/opengauss7/config/entrypoint.sh:/usr/local/bin/entrypoint.sh:ro\n"
)


def main() -> None:
    path = sys.argv[1]
    with open(path, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    if "config/entrypoint.sh:/usr/local/bin/entrypoint.sh:ro" in text:
        print("[SKIP] entrypoint mount already present")
        return
    nl = "\r\n" if "\r\n" in text else "\n"
    target = TARGET.replace("\n", nl)
    insert = INSERT.replace("\n", nl)
    if text.count(target) != 1:
        raise SystemExit(f"[FAIL] expected 1 bashrc mount line, got {text.count(target)}")
    text = text.replace(target, insert)
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print("[OK] compose patched")


if __name__ == "__main__":
    main()
