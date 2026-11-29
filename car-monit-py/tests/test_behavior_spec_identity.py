from __future__ import annotations

import asyncio
import json
import importlib.util
from pathlib import Path

import pytest

from app.api.common import behavior_spec_identity_controller as identity_controller
from app.api.common.behavior_spec_identity_controller import (
    build_identity_payload,
    create_behavior_spec_identity_router,
)


_BUILD_SCRIPT = Path(__file__).parents[1] / "scripts" / "embed_build_info.py"
_BUILD_SPEC = importlib.util.spec_from_file_location("embed_build_info", _BUILD_SCRIPT)
_BUILD_MODULE = importlib.util.module_from_spec(_BUILD_SPEC)
assert _BUILD_SPEC.loader is not None
_BUILD_SPEC.loader.exec_module(_BUILD_MODULE)


def test_python_build_info_is_embedded_from_build_argument() -> None:
    rendered = _BUILD_MODULE.render_build_info("a" * 40)
    assert f"BUILD_REF = {'a' * 40!r}" in rendered
    with pytest.raises(ValueError):
        _BUILD_MODULE.render_build_info("latest")


def test_identity_payload_contains_exact_contract_fields() -> None:
    payload = build_identity_payload(
        "behavior-spec-isolated",
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    )
    assert payload == {
        "schema_version": "1.0.0",
        "environment_id": "behavior-spec-isolated",
        "variant": "python",
        "build_ref": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    }


def test_identity_router_returns_no_store_json(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "behavior-spec-isolated")
    monkeypatch.setattr(identity_controller, "BUILD_REF", "b" * 40)
    router = create_behavior_spec_identity_router()
    route = next(route for route in router.routes if route.path.endswith("/identity"))

    response = asyncio.run(route.endpoint())

    assert response.status_code == 200
    assert response.media_type == "application/json"
    assert response.headers["cache-control"] == "no-store"
    assert json.loads(response.body) == {
        "schema_version": "1.0.0",
        "environment_id": "behavior-spec-isolated",
        "variant": "python",
        "build_ref": "b" * 40,
    }


@pytest.mark.parametrize(
    ("environment_id", "build_ref"),
    [
        ("", "a" * 40),
        ("invalid environment", "a" * 40),
        ("behavior-spec-isolated", "latest"),
        ("behavior-spec-isolated", ""),
    ],
)
def test_runtime_identity_does_not_read_build_ref_from_environment(
    monkeypatch: pytest.MonkeyPatch,
    environment_id: str,
    build_ref: str,
) -> None:
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", environment_id)
    monkeypatch.setenv("BEHAVIOR_SPEC_PYTHON_BUILD_REF", build_ref)
    monkeypatch.setattr(identity_controller, "BUILD_REF", "unknown")
    with pytest.raises(ValueError):
        create_behavior_spec_identity_router()


def test_identity_payload_rejects_invalid_environment_or_build(
    environment_id: str,
    build_ref: str,
) -> None:
    with pytest.raises(ValueError):
        build_identity_payload(environment_id, build_ref)
