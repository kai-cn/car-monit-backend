"""Structural validation for shared language-neutral behavior contract fixtures."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict

import pytest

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
    ],
)
def test_contract_fixture_contains_required_cases(name: str, required_ids: set[str]) -> None:
    contract = _load_contract(name)
    actual_ids = {case["id"] for case in contract["cases"]}
    assert required_ids <= actual_ids
