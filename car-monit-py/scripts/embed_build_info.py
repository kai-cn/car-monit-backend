"""将构建流水线提供的 Git revision 固化到 Python 镜像源码包。"""

from __future__ import annotations

import os
import re
from pathlib import Path

BUILD_REF_PATTERN = re.compile(
    r"^(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|sha256:[0-9a-fA-F]{64}|"
    r"[A-Za-z0-9._/-]+@sha256:[0-9a-fA-F]{64})$"
)


def render_build_info(build_ref: str) -> str:
    """生成安全的 Python 源码常量；不允许把未校验字符串写入模块。"""
    if build_ref != "unknown" and not BUILD_REF_PATTERN.fullmatch(build_ref):
        raise ValueError("BEHAVIOR_SPEC_PYTHON_BUILD_REF must be a full Git SHA or SHA-256 digest")
    return (
        '"""构建阶段写入的 Python 服务源码版本。"""\\n\\n'
        f"BUILD_REF = {build_ref!r}\\n"
    )


def main() -> int:
    build_ref = os.environ.get("BEHAVIOR_SPEC_PYTHON_BUILD_REF", "unknown")
    target = Path(__file__).resolve().parents[1] / "app" / "build_info.py"
    target.write_text(render_build_info(build_ref), encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
