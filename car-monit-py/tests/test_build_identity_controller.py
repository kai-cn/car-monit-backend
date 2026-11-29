from __future__ import annotations

from fastapi.testclient import TestClient


def test_build_identity_returns_exact_non_secret_runtime_metadata(
    client: TestClient, monkeypatch
) -> None:
    build_ref = "a" * 40
    environment_id = "behavior-spec-isolated"
    monkeypatch.setenv("BEHAVIOR_SPEC_BUILD_REF", build_ref)
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", environment_id)

    response = client.get("/.well-known/behavior-spec-build")

    assert response.status_code == 200
    assert response.headers["cache-control"] == "no-store"
    assert response.json() == {
        "schema_version": "1.0.0",
        "variant": "python",
        "build_ref": build_ref,
        "environment_id": environment_id,
    }
    assert set(response.json()) == {
        "schema_version", "variant", "build_ref", "environment_id"
    }


def test_build_identity_is_anonymous_and_does_not_touch_dependencies(
    client: TestClient, monkeypatch
) -> None:
    monkeypatch.setenv("BEHAVIOR_SPEC_BUILD_REF", "b" * 40)
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "isolated-staging-01")

    response = client.get("/.well-known/behavior-spec-build")

    assert response.status_code == 200
    assert response.headers["content-type"].startswith("application/json")


def test_build_identity_fails_closed_when_environment_is_missing(
    client: TestClient, monkeypatch
) -> None:
    monkeypatch.delenv("BEHAVIOR_SPEC_BUILD_REF", raising=False)
    monkeypatch.delenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", raising=False)

    response = client.get("/.well-known/behavior-spec-build")

    assert response.status_code == 503
    assert response.headers["cache-control"] == "no-store"
    assert response.json() == {"error": "build identity is not configured"}


def test_build_identity_rejects_mutable_tags_and_invalid_environment(
    client: TestClient, monkeypatch
) -> None:
    monkeypatch.setenv("BEHAVIOR_SPEC_BUILD_REF", "release-2026.11.29")
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "isolated-staging-01")
    response = client.get("/.well-known/behavior-spec-build")
    assert response.status_code == 503

    monkeypatch.setenv("BEHAVIOR_SPEC_BUILD_REF", "c" * 40)
    monkeypatch.setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", " ")
    response = client.get("/.well-known/behavior-spec-build")
    assert response.status_code == 503
