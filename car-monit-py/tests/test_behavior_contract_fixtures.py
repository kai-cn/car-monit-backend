"""Structural validation for shared language-neutral behavior contract fixtures."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict

import pytest

from app.common.core.domain.entity.sys_role import SysRole
from app.common.core.domain.entity.sys_user import SysUser
from app.common.core.domain.model.login_user import LoginUser
from app.framework.aspectj import data_scope_aspect as aspect

ROOT = Path(__file__).resolve().parents[2]
CONTRACTS = ROOT / "docs" / "behavior-contracts" / "security"


def _load_contract(name: str) -> Dict[str, Any]:
    path = CONTRACTS / name
    contract = json.loads(path.read_text(encoding="utf-8"))
    assert contract["contractVersion"] == "1.0.0"
    assert contract["contractId"]
    assert contract["domain"]
    assert contract["description"]
    cases = contract["cases"]
    assert isinstance(cases, list) and cases
    identifiers = [case["id"] for case in cases]
    assert len(identifiers) == len(set(identifiers)), f"duplicate case id in {name}"
    for case in cases:
        assert case["purpose"]
        assert isinstance(case["input"], dict)
        assert isinstance(case["expected"], dict)
        assert case["priority"] in {"P0", "P1", "P2"}
    return contract


@pytest.mark.parametrize(
    ("name", "required_ids"),
    [
        (
            "datascope.v1.json",
            {
                "admin-clears-stale-predicate",
                "all-grant-clears-stale-predicate",
                "empty-roles-deny-all",
                "unknown-scope-deny-all",
                "multiple-roles-union",
                "all-user-department-role-mappers-apply-filter",
            },
        ),
        (
            "quartz-invoke.v1.json",
            {
                "registered-bean-target",
                "trusted-task-class-allowed",
                "untrusted-class-rejected-before-load",
                "private-method-rejected",
                "static-method-rejected",
                "typed-argument-conversion",
            },
        ),
        (
            "generator-path.v1.json",
            {
                "default-output-under-src",
                "relative-custom-output-allowed",
                "absolute-output-outside-root-rejected",
                "template-class-name-traversal-rejected",
                "symlink-escape-rejected",
            },
        ),
        (
            "observability.v1.json",
            {
                "operation-request-secrets-redacted",
                "operation-response-secrets-redacted",
                "unexpected-exception-message-masked",
                "duplicate-submit-atomic-reservation",
                "redis-repeat-key-hides-raw-values",
                "sql-parameter-logging-opt-in",
            },
        ),
    ],
)
def test_contract_fixture_contains_required_cases(name: str, required_ids: set[str]) -> None:
    contract = _load_contract(name)
    actual_ids = {case["id"] for case in contract["cases"]}
    assert required_ids <= actual_ids


@pytest.mark.parametrize(
    "case_id",
    ["empty-roles-deny-all", "all-grant-clears-stale-predicate", "department-scope"],
)
def test_datascope_adapter_executes_shared_contract_case(
    case_id: str, monkeypatch: pytest.MonkeyPatch
) -> None:
    contract = _load_contract("datascope.v1.json")
    case = next(item for item in contract["cases"] if item["id"] == case_id)
    principal = case["input"]["principal"]
    scope_map = {
        "ALL": aspect.DATA_SCOPE_ALL,
        "CUSTOM": aspect.DATA_SCOPE_CUSTOM,
        "DEPT": aspect.DATA_SCOPE_DEPT,
        "DEPT_AND_CHILD": aspect.DATA_SCOPE_DEPT_AND_CHILD,
        "SELF": aspect.DATA_SCOPE_SELF,
    }
    roles = [
        SysRole(role_id=role.get("roleId"), data_scope=scope_map.get(role.get("scope"), role.get("scope")))
        for role in principal.get("roles", [])
    ]
    user = SysUser(
        user_id=principal.get("userId"),
        dept_id=principal.get("departmentId"),
        admin=principal.get("administrator", False),
        roles=roles,
    )
    entity = SysUser(params=case["input"].get("requestParameters", {}).copy())
    monkeypatch.setattr(aspect, "_current_login_user", lambda: LoginUser(user=user))

    aspect.apply_data_scope(entity, "d", "u")

    decision = case["expected"]["decision"]
    if decision == "unrestricted":
        assert "dataScope" not in entity.params
    elif decision == "deny_all":
        assert "1=0" in entity.params["dataScope"]
        assert "1=1" not in entity.params["dataScope"]
    else:
        predicate = case["expected"]["predicate"]
        assert predicate["op"] == "eq"
        if predicate["field"] == "department.id":
            assert f"d.dept_id = {predicate['value']}" in entity.params["dataScope"]
