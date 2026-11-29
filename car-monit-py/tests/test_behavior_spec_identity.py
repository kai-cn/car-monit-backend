from __future__ import annotations

import asyncio
import json

import pytest

from app.api.common import behavior_spec_identity_controller as identity_controller
from app.api.common.behavior_spec_identity_controller import (
    build_identity_payload,
    create_behavior_spec_identity_router,
)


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
def test_runtime_identity_does_not_read_build_ref_from_environment(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "behavior-spec-isolated")
    monkeypatch.setenv("BEHAVIOR_SPEC_PYTHON_BUILD_REF", "f" * 40)
    monkeypatch.setattr(identity_controller, "BUILD_REF", "unknown")
    with pytest.raises(ValueError):
        create_behavior_spec_identity_router()


def test_identity_payload_rejects_invalid_environment_or_build(
    environment_id: str,
    build_ref: str,
) -> None:
    with pytest.raises(ValueError):
        build_identity_payload(environment_id, build_ref)
