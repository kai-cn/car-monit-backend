"""只读部署身份端点，供隔离行为矩阵核验实际运行版本。"""

from __future__ import annotations

import os
import re

from fastapi import APIRouter
from fastapi.responses import JSONResponse

router = APIRouter(tags=["behavior-spec"])
BUILD_REF_RE = re.compile(r"^(?:[0-9a-f]{40}|[0-9a-f]{64}|sha256:[0-9a-f]{64})$")
ENVIRONMENT_ID_RE = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$")


@router.get("/.well-known/behavior-spec-build")
def behavior_spec_build_identity() -> JSONResponse:
    """返回最小部署标识；未配置完整身份时不回退到可变默认值。"""
    build_ref = os.environ.get("BEHAVIOR_SPEC_BUILD_REF", "")
    environment_id = os.environ.get("BEHAVIOR_SPEC_ENVIRONMENT_ID", "")
    if not BUILD_REF_RE.fullmatch(build_ref) or not ENVIRONMENT_ID_RE.fullmatch(environment_id):
        return JSONResponse(
            status_code=503,
            content={"error": "build identity is not configured"},
            headers={"Cache-Control": "no-store"},
        )
    return JSONResponse(
        content={
            "schema_version": "1.0.0",
            "variant": "python",
            "build_ref": build_ref,
            "environment_id": environment_id,
        },
        headers={"Cache-Control": "no-store"},
    )
