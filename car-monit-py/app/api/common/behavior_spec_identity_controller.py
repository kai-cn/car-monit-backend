"""隔离行为测试矩阵使用的 Python 运行时部署身份端点。"""

from __future__ import annotations

import os
import re
from typing import Any

from fastapi import APIRouter
from fastapi.responses import JSONResponse

from app.build_info import BUILD_REF

IDENTITY_PATH = "/.well-known/behavior-spec/identity"
_ENVIRONMENT_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$")
_BUILD_REF = re.compile(
    r"^(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|sha256:[0-9a-fA-F]{64}|"
    r"[A-Za-z0-9._/-]+@sha256:[0-9a-fA-F]{64})$"
)


def build_identity_payload(
    environment_id: str | None = None,
    build_ref: str | None = None,
) -> dict[str, str]:
    """构造并校验 Python 服务部署身份，不读取业务数据或认证凭据。"""
    environment_id = environment_id if environment_id is not None else os.getenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "")
    build_ref = build_ref if build_ref is not None else BUILD_REF
    if not _ENVIRONMENT_ID.fullmatch(environment_id):
        raise ValueError("BEHAVIOR_SPEC_ENVIRONMENT_ID is missing or invalid")
    if not _BUILD_REF.fullmatch(build_ref):
        raise ValueError("BEHAVIOR_SPEC_PYTHON_BUILD_REF must be an immutable commit SHA or SHA-256 digest")
    return {
        "schema_version": "1.0.0",
        "environment_id": environment_id,
        "variant": "python",
        "build_ref": build_ref,
    }


def create_behavior_spec_identity_router() -> APIRouter:
    """创建身份路由；调用方仅应在隔离部署显式启用时注册。"""
    identity = build_identity_payload()
    router = APIRouter()

    @router.get(IDENTITY_PATH)
    async def get_behavior_spec_identity() -> JSONResponse:
        return JSONResponse(identity, headers={"Cache-Control": "no-store"})

    return router
